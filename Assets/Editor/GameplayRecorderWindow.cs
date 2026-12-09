using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace CrimeCity.EditorTools
{
    public sealed class GameplayRecorderWindow : EditorWindow
    {
        [SerializeField] private int width = 1920;
        [SerializeField] private int height = 1080;
        [SerializeField] private int fps = 30;
        [SerializeField] private bool includeAudio = true;
        [SerializeField] private string outputFolder = "Recordings";
        private RecorderController controller;
        private RecorderControllerSettings settings;
        private MovieRecorderSettings movie;
        private VisualElement options;
        private Button startButton;
        private Button stopButton;
        private Label status;
        private string message = "Enter Play Mode, then start recording.";
        private string outputFile;

        [MenuItem("Tools/Gameplay Recorder")]
        public static void Open()
        {
            GetWindow<GameplayRecorderWindow>("Gameplay Recorder");
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += StopRecording;
            EditorApplication.quitting += StopRecording;
        }

        private void OnDisable()
        {
            StopRecording();
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= StopRecording;
            EditorApplication.quitting -= StopRecording;
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.Add(new HelpBox(
                "Records the Game View, including game UI, as an MP4. Enter Play Mode first. " +
                "Closing this window or leaving Play Mode stops recording.", HelpBoxMessageType.Info));
            options = new VisualElement();
            rootVisualElement.Add(options);
            var widthField = new IntegerField("Width") { value = width };
            widthField.RegisterValueChangedCallback(e => width = e.newValue);
            options.Add(widthField);
            var heightField = new IntegerField("Height") { value = height };
            heightField.RegisterValueChangedCallback(e => height = e.newValue);
            options.Add(heightField);
            var fpsField = new IntegerField("FPS (1-60)") { value = fps };
            fpsField.RegisterValueChangedCallback(e => fps = e.newValue);
            options.Add(fpsField);
            var audioField = new Toggle("Include game audio") { value = includeAudio };
            audioField.RegisterValueChangedCallback(e => includeAudio = e.newValue);
            options.Add(audioField);
            var folderField = new TextField("Output folder") { value = outputFolder };
            folderField.RegisterValueChangedCallback(e => outputFolder = e.newValue);
            options.Add(folderField);
            options.Add(new Button(() =>
            {
                var selected = EditorUtility.OpenFolderPanel("Recording folder", Application.dataPath, "");
                if (!string.IsNullOrEmpty(selected)) folderField.value = selected;
            }) { text = "Choose Folder" });
            startButton = new Button(StartRecording) { text = "Start Recording" };
            stopButton = new Button(StopRecording) { text = "Stop Recording" };
            rootVisualElement.Add(startButton);
            rootVisualElement.Add(stopButton);
            rootVisualElement.Add(new Button(() =>
            {
                try
                {
                    var folder = ResolveFolder();
                    Directory.CreateDirectory(folder);
                    EditorUtility.RevealInFinder(folder);
                }
                catch (Exception ex) { message = ex.Message; }
            }) { text = "Open Recordings Folder" });
            status = new Label();
            rootVisualElement.Add(status);
            rootVisualElement.schedule.Execute(UpdateControls).Every(250);
            UpdateControls();
        }

        private string ResolveFolder()
        {
            if (string.IsNullOrWhiteSpace(outputFolder))
                throw new ArgumentException("Choose an output folder.");
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath), outputFolder));
        }

        private void StartRecording()
        {
            if (controller != null || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            try
            {
                if (width < 16 || height < 16 || width > 4096 || height > 2160 || width % 2 != 0 || height % 2 != 0)
                    throw new ArgumentException("Use even dimensions: width 16-4096 and height 16-2160.");
                if (fps < 1 || fps > 60) throw new ArgumentException("FPS must be between 1 and 60.");
                var folder = ResolveFolder();
                Directory.CreateDirectory(folder);
                outputFile = Path.Combine(folder, "Gameplay_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
                settings = CreateInstance<RecorderControllerSettings>();
                settings.hideFlags = HideFlags.HideAndDontSave;
                settings.SetRecordModeToManual();
                settings.FrameRate = fps;
                settings.FrameRatePlayback = FrameRatePlayback.Constant;
                settings.CapFrameRate = true;
                movie = CreateInstance<MovieRecorderSettings>();
                movie.hideFlags = HideFlags.HideAndDontSave;
                movie.name = "Gameplay";
                movie.Enabled = true;
                movie.EncoderSettings = new CoreEncoderSettings
                {
                    Codec = CoreEncoderSettings.OutputCodec.MP4,
                    EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
                };
                movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = width, OutputHeight = height };
                movie.CaptureAudio = includeAudio;
                movie.OutputFile = outputFile.Replace('\\', '/');
                settings.AddRecorderSettings(movie);
                controller = new RecorderController(settings);
                controller.PrepareRecording();
                if (!controller.StartRecording()) throw new InvalidOperationException("Recorder could not start. Check the Unity Console.");
                message = "Recording: " + Path.GetFileName(outputFile) + ".mp4";
            }
            catch (Exception ex)
            {
                StopRecording();
                message = "Recording failed: " + ex.Message;
                Debug.LogException(ex);
            }
            UpdateControls();
        }

        private void StopRecording()
        {
            if (controller == null && settings == null && movie == null) return;
            try
            {
                controller?.StopRecording();
                message = File.Exists(outputFile + ".mp4")
                    ? "Saved: " + outputFile + ".mp4"
                    : "Recording stopped. Check the Console if no video was created.";
            }
            catch (Exception ex)
            {
                message = "Could not finalize recording: " + ex.Message;
                Debug.LogException(ex);
            }
            finally
            {
                controller = null;
                if (settings != null) DestroyImmediate(settings);
                if (movie != null) DestroyImmediate(movie);
                settings = null;
                movie = null;
            }
            UpdateControls();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) StopRecording();
            UpdateControls();
        }

        private void UpdateControls()
        {
            if (startButton == null) return;
            var active = controller != null;
            options.SetEnabled(!active);
            startButton.SetEnabled(!active && EditorApplication.isPlaying && !EditorApplication.isPaused && !EditorApplication.isCompiling);
            stopButton.SetEnabled(active);
            status.text = message;
        }
    }
}
