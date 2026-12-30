using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem.UI;
using TMPro;

namespace CanEmAll.Editor
{
    public static class FactorySceneSetup
    {
        const string Root = "Assets/CanEmAll/";
        static Material teal, dark, yellow, silver, creatureMaterial;
        static Material Mat(string name, Color color)
        {
            string path = Root + "Art/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", .35f); return m;
        }
        static GameObject Object(string name, Transform parent, Vector3 position)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = position; return g;
        }
        static GameObject Shape(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider = true)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; g.transform.SetParent(parent, false);
            g.transform.localPosition = position; g.transform.localScale = scale; g.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }
        [MenuItem("Can Em All/1. Create gameplay assets")]
        public static string CreateAssets()
        {
            teal = Mat("Crate_Teal", new Color(.08f, .65f, .69f));
            dark = Mat("Industrial_Dark", new Color(.035f, .07f, .12f));
            yellow = Mat("Can_Label", new Color(1, .62f, .08f));
            silver = Mat("Brushed_Metal", new Color(.65f, .75f, .8f));
            creatureMaterial = Mat("Creature_Atlas_URP", Color.white);
            creatureMaterial.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Art/Creatures/Creatures_Shared_Atlas.png");
            var textureImporter = AssetImporter.GetAtPath(Root + "Art/Creatures/Creatures_Shared_Atlas.png") as TextureImporter;
            if (textureImporter) { textureImporter.maxTextureSize = 2048; textureImporter.mipmapEnabled = true; textureImporter.SaveAndReimport(); }
            foreach (string name in new[] { "Orange", "Blue", "Pink", "Red", "Creepy" }) CreateCreature(name);
            CreateCan(); CreateCrate(); CreateUpgrades();
            AssetDatabase.SaveAssets(); return "Five creature prefabs, can, crate and seven upgrades saved.";
        }
        static void CreateCreature(string name)
        {
            string path = Root + "Art/Creatures/" + name + "_Creature.fbx";
            var g = new GameObject(name + " Creature");
            var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), g.transform);
            model.name = "Visual";
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) { bounds.Encapsulate(r.bounds); r.sharedMaterial = creatureMaterial; }
            float scale = 1.05f / Mathf.Max(.01f, bounds.size.y);
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(-bounds.center.x * scale, -bounds.min.y * scale, -bounds.center.z * scale);
            var body = g.AddComponent<Rigidbody>(); body.mass = 1.3f; body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate; body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var capsule = g.AddComponent<CapsuleCollider>(); capsule.height = 1.05f; capsule.radius = .3f; capsule.center = Vector3.up * .525f;
            var item = g.AddComponent<FactoryItem>(); item.kind = FactoryItemKind.Creature; item.available = false;
            item.itemName = name + " Creature"; item.pickedPosition = new Vector3(0, -.35f, 0); item.pickedAngle = new Vector3(0, 90, 80);
            var agent = g.AddComponent<NavMeshAgent>(); agent.radius = .3f; agent.height = 1.1f; agent.speed = 1.8f; agent.angularSpeed = 240; agent.acceleration = 7; agent.stoppingDistance = .2f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            var creature = g.AddComponent<FactoryCreature>(); creature.visual = model.transform;
            FactoryCreatureAnimationSetup.Configure(model, name);
            PrefabUtility.SaveAsPrefabAsset(g, Root + "Prefabs/" + name + "Creature.prefab"); UnityEngine.Object.DestroyImmediate(g);
        }
        static void CreateCan()
        {
            var g = new GameObject("Factory Can");
            Shape("Label", PrimitiveType.Cylinder, g.transform, Vector3.zero, new Vector3(.3f, .22f, .3f), yellow, false);
            Shape("Lid", PrimitiveType.Cylinder, g.transform, Vector3.up * .225f, new Vector3(.315f, .015f, .315f), silver, false);
            Shape("Base", PrimitiveType.Cylinder, g.transform, Vector3.down * .225f, new Vector3(.315f, .015f, .315f), silver, false);
            var c = g.AddComponent<CapsuleCollider>(); c.radius = .16f; c.height = .48f;
            var b = g.AddComponent<Rigidbody>(); b.mass = .3f; b.interpolation = RigidbodyInterpolation.Interpolate; b.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var item = g.AddComponent<FactoryItem>(); item.kind = FactoryItemKind.Can; item.itemName = "Can";
            item.pickedPosition = new Vector3(0, -.1f, 0);
            PrefabUtility.SaveAsPrefabAsset(g, Root + "Prefabs/Can.prefab"); UnityEngine.Object.DestroyImmediate(g);
        }
        static void CreateCrate()
        {
            var g = new GameObject("Carry Crate");
            Shape("Base", PrimitiveType.Cube, g.transform, Vector3.zero, new Vector3(1.35f, .12f, 1f), teal);
            for (int side = -1; side <= 1; side += 2)
            {
                Shape("Long rim", PrimitiveType.Cube, g.transform, new Vector3(0, .65f, side * .48f), new Vector3(1.35f, .1f, .08f), teal);
                Shape("Short rim", PrimitiveType.Cube, g.transform, new Vector3(side * .64f, .65f, 0), new Vector3(.08f, .1f, 1), teal);
                for (int i = 0; i < 7; i++) Shape("Long slat", PrimitiveType.Cube, g.transform, new Vector3(-.6f + i * .2f, .33f, side * .48f), new Vector3(.06f, .6f, .06f), teal, false);
                for (int i = 0; i < 5; i++) Shape("Short slat", PrimitiveType.Cube, g.transform, new Vector3(side * .64f, .33f, -.4f + i * .2f), new Vector3(.06f, .6f, .06f), teal, false);
                var wall = Object("Containment wall", g.transform, new Vector3(0, .33f, side * .48f)).AddComponent<BoxCollider>(); wall.size = new Vector3(1.35f, .65f, .08f);
                wall = Object("Containment wall", g.transform, new Vector3(side * .64f, .33f, 0)).AddComponent<BoxCollider>(); wall.size = new Vector3(.08f, .65f, 1);
            }
            var body = g.AddComponent<Rigidbody>(); body.mass = 2; body.interpolation = RigidbodyInterpolation.Interpolate; body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var item = g.AddComponent<FactoryItem>(); item.kind = FactoryItemKind.Crate; item.itemName = "Carry Crate"; item.pickedPosition = new Vector3(0, -.55f, 0);
            g.AddComponent<FactoryCrate>();
            var trigger = g.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.center = Vector3.up * .4f; trigger.size = new Vector3(1.15f, .6f, .8f);
            PrefabUtility.SaveAsPrefabAsset(g, Root + "Prefabs/Crate.prefab"); UnityEngine.Object.DestroyImmediate(g);
        }
        static void CreateUpgrades()
        {
            string[] titles = { "Steel Fist", "Fast Hands", "Two for One", "More Creatures", "Professional Yeeter", "Quick Feet", "Endurance" };
            string[] descriptions = { "+1 punch damage", "+25% punch speed", "+1 can per creature", "+1 creature per delivery", "+35% throw strength", "+15% movement speed", "+25 maximum stamina" };
            float[] amounts = { 1, .25f, 1, 1, .35f, .15f, 25 };
            for (int i = 0; i < titles.Length; i++)
            {
                string path = Root + "Settings/" + ((UpgradeEffect)i) + ".asset";
                var u = AssetDatabase.LoadAssetAtPath<FactoryUpgrade>(path);
                if (!u) { u = ScriptableObject.CreateInstance<FactoryUpgrade>(); AssetDatabase.CreateAsset(u, path); }
                u.id = ((UpgradeEffect)i).ToString(); u.effect = (UpgradeEffect)i; u.title = titles[i]; u.description = descriptions[i]; u.amount = amounts[i]; u.baseCost = i == 0 ? 1 : 3; u.maxLevel = i == 2 ? 1 : 3;
                if (i > 0) u.prerequisite = AssetDatabase.LoadAssetAtPath<FactoryUpgrade>(Root + "Settings/Damage.asset");
                EditorUtility.SetDirty(u);
            }
        }
        [MenuItem("Can Em All/2. Integrate into Can_Em_All scene")]
        public static string BuildScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Can_Em_All.unity") throw new InvalidOperationException("Open Can_Em_All before integrating.");
            if (GameObject.Find("Factory Gameplay")) throw new InvalidOperationException("Factory Gameplay already exists. Edit the existing setup instead of rebuilding it.");
            dark = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Industrial_Dark.mat");
            teal = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Crate_Teal.mat");
            yellow = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Can_Label.mat");
            silver = AssetDatabase.LoadAssetAtPath<Material>(Root + "Art/Brushed_Metal.mat");
            var root = new GameObject("Factory Gameplay"); Undo.RegisterCreatedObjectUndo(root, "Integrate factory gameplay");
            var session = root.AddComponent<FactorySession>();
            var geometry = GameObject.Find("Game_Env");
            var nav = geometry.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
            nav.collectObjects = Unity.AI.Navigation.CollectObjects.Children;
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.overrideVoxelSize = true; nav.voxelSize = .12f;
            nav.BuildNavMesh();
            if (nav.navMeshData) { AssetDatabase.CreateAsset(nav.navMeshData, Root + "Settings/FactoryNavMesh.asset"); EditorUtility.SetDirty(nav); }
            var playerObj = Object("RFPS Factory Player", root.transform, new Vector3(-14.84f, 1.1f, .65f));
            var capsule = playerObj.AddComponent<CapsuleCollider>(); capsule.height = 1.9f; capsule.radius = .32f;
            var physics = new PhysicsMaterial("RFPS zero friction") { dynamicFriction = 0, staticFriction = 0, frictionCombine = PhysicsMaterialCombine.Minimum };
            AssetDatabase.CreateAsset(physics, Root + "Settings/PlayerFriction.physicMaterial"); capsule.sharedMaterial = physics;
            playerObj.AddComponent<Rigidbody>().mass = 75;
            var input = playerObj.AddComponent<FactoryInput>();
            var walker = playerObj.AddComponent<RFPS.FPSRigidBodyWalker>();
            var player = playerObj.AddComponent<FactoryPlayer>(); player.input = input; player.session = session; session.player = player;
            var look = Object("RFPS Look Pivot", playerObj.transform, new Vector3(0, .62f, 0));
            var mouseLook = look.AddComponent<RFPS.SmoothMouseLook>(); mouseLook.InputComponent = input; mouseLook.sensitivity = 4;
            var camera = Camera.main; Undo.RecordObject(camera.transform, "Attach camera to RFPS");
            camera.transform.SetParent(look.transform, false); camera.transform.localPosition = Vector3.zero; camera.transform.localRotation = Quaternion.identity;
            camera.fieldOfView = 70; camera.nearClipPlane = .06f; camera.farClipPlane = 100;
            player.view = camera; walker.CameraObj = look.transform;
            player.holdPoint = Object("Picked Object Parent", camera.transform, new Vector3(0, -.12f, 1.6f)).transform;
            // Simple stylized gloves are explicit placeholder art; movement/look are the extracted RFPS code.
            player.leftHand = MakeHand(camera.transform, -1); player.rightHand = MakeHand(camera.transform, 1);
            session.feedback = Object("Pooled Feedback", root.transform, Vector3.zero).AddComponent<FactoryFeedback>(); session.feedback.view = camera;
            session.creaturePrefabs = new[] { "Orange", "Blue", "Pink", "Red", "Creepy" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/" + n + "Creature.prefab").GetComponent<FactoryItem>()).ToArray();
            session.canPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Can.prefab").GetComponent<FactoryItem>();
            session.upgrades = Enum.GetValues(typeof(UpgradeEffect)).Cast<UpgradeEffect>().Select(e => AssetDatabase.LoadAssetAtPath<FactoryUpgrade>(Root + "Settings/" + e + ".asset")).ToArray();
            session.deliveryPoint = Object("Creature Delivery", root.transform, new Vector3(-7.2f, .3f, 27.8f)).transform;
            session.canOutlet = Object("Can Outlet", root.transform, new Vector3(-6.15f, 1f, 4.8f)).transform;
            session.elevator = Object("Shift Exit", root.transform, new Vector3(-14.84f, 1f, .6f)).transform;
            session.truckDoor = GameObject.Find("Truck_Door").transform; session.liftDoor = GameObject.Find("Lift_Door").transform;
            session.blades = new[] { "shaft_01", "shaft_02", "shaft_03", "shaft_04" }.Select(n => GameObject.Find(n).transform).ToArray();
            session.shiftLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type != LightType.Rectangle).ToArray();
            Receiver("Grinder Intake", root.transform, new Vector3(-6.14f, -1.2f, 11.45f), new Vector3(3.1f, 2.8f, 4), false, session);
            // Cans_Hole model has a deliberately offset pivot. The mouth is on the processing side.
            Receiver("Can Sales Funnel", root.transform, new Vector3(4.4f, 1.5f, 5.6f), new Vector3(3.5f, 3f, 2.5f), true, session);
            for (int i = 0; i < 2; i++)
            {
                var crate = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Crate.prefab"));
                crate.transform.SetParent(root.transform); crate.transform.position = new Vector3(-2 + i * 1.7f, .2f, 4);
            }
            MakeTruck(root.transform);
            MakeWorldSign("Sell Sign", root.transform, new Vector3(3f, 3.8f, 5.6f), new Vector3(0, 90, 0), "SELL CANS\n$1 EACH", 3.2f);
            MakeWorldSign("Grinder Sign", root.transform, new Vector3(-6.15f, 1.1f, 13.6f), Vector3.zero, "GRINDER\nKNOCKED-OUT CREATURES", 2);
            MakeWorldSign("Lift Sign", root.transform, new Vector3(-14.84f, 3.3f, -.75f), Vector3.zero, "SHIFT EXIT\nUPGRADES", 3);
            // Sits on the left half of the tilted poster screen above the truck door, just in front of its glass.
            var board = MakeWorldSign("Factory Board", root.transform, new Vector3(-7.701f, 3.925f, 30.274f), new Vector3(-15.96f, 0, 0), "<size=70%>PROCESSED</size>\n<color=#F2FF5C>0</color>\n<size=70%>CANS SOLD</size>\n<color=#F2FF5C>0</color>", 2.2f);
            board.rectTransform.sizeDelta = new Vector2(1.24f, .84f); board.alignment = TextAlignmentOptions.MidlineLeft;
            board.fontStyle = FontStyles.Bold; board.color = Color.white; board.lineSpacing = -5f;
            board.enableAutoSizing = true; board.fontSizeMin = 1f; board.fontSizeMax = 3.4f;
            var boardMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Can Em All/Art/Materials/Board Text Outline.mat");
            if (boardMat) board.fontSharedMaterial = boardMat;
            BuildHud(root.transform, session, board);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return "RFPS, creatures, navmesh, factory pipeline and touch HUD saved in Can_Em_All.";
        }
        static Transform MakeHand(Transform camera, int side)
        {
            var hand = Object(side < 0 ? "Left Glove" : "Right Glove", camera, new Vector3(side * .35f, -.3f, .55f));
            Shape("Glove", PrimitiveType.Sphere, hand.transform, Vector3.zero, new Vector3(.19f, .15f, .23f), dark, false);
            Shape("Sleeve", PrimitiveType.Capsule, hand.transform, new Vector3(0, -.12f, -.13f), new Vector3(.13f, .18f, .13f), silver, false).transform.localRotation = Quaternion.Euler(55, 0, 0);
            for (int i = 0; i < 4; i++) Shape("Knuckle", PrimitiveType.Sphere, hand.transform, new Vector3(-.065f + i * .043f, .03f, .085f), Vector3.one * .06f, dark, false);
            return hand.transform;
        }
        static FactoryReceiver Receiver(string name, Transform parent, Vector3 position, Vector3 size, bool sells, FactorySession session)
        {
            var g = Object(name, parent, position); var box = g.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = size;
            var receiver = g.AddComponent<FactoryReceiver>(); receiver.sellsCans = sells; receiver.session = session; return receiver;
        }
        static void MakeTruck(Transform parent)
        {
            var truck = Object("Delivery Truck", parent, new Vector3(-7.2f, 0, 32.8f));
            Shape("Truck bed", PrimitiveType.Cube, truck.transform, new Vector3(0, .5f, 0), new Vector3(2.2f, .25f, 3.5f), dark);
            Shape("Cargo roof", PrimitiveType.Cube, truck.transform, new Vector3(0, 2.4f, 0), new Vector3(2.2f, .15f, 3.5f), yellow);
            foreach (int side in new[] { -1, 1 })
            {
                Shape("Cargo side", PrimitiveType.Cube, truck.transform, new Vector3(side * 1.05f, 1.5f, 0), new Vector3(.12f, 1.8f, 3.5f), dark);
                Shape("Wheel", PrimitiveType.Cylinder, truck.transform, new Vector3(side * 1.05f, .4f, -.9f), new Vector3(.7f, .14f, .7f), dark).transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
        }
        static TextMeshPro MakeWorldSign(string name, Transform parent, Vector3 position, Vector3 euler, string text, float size)
        {
            var g = Object(name, parent, position); g.transform.rotation = Quaternion.Euler(euler);
            var label = g.AddComponent<TextMeshPro>(); label.text = text; label.fontSize = size; label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(6, 2); label.color = new Color(.65f, 1, .85f); return label;
        }
        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 size, Vector2 position)
        {
            var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor; r.sizeDelta = size; r.anchoredPosition = position; return r;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        static UnityEngine.UI.Image Panel(RectTransform r, Color color, bool raycast = false)
        {
            var image = r.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = raycast; return image;
        }
        static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 size, Vector2 position, string value, float fontSize)
        {
            var r = Rect(name, parent, anchor, size, position); var text = r.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value; text.fontSize = fontSize; text.color = Color.white; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false; return text;
        }
        static UnityEngine.UI.Button Button(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string title, UnityEngine.Events.UnityAction action)
        {
            var r = Rect(name, parent, anchor, size, position); var image = Panel(r, new Color(.03f, .16f, .21f, .94f), true);
            var b = r.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = image;
            var colors = b.colors; colors.highlightedColor = new Color(.4f, 1, .85f); colors.pressedColor = new Color(1, .65f, .2f); colors.disabledColor = new Color(.5f, .5f, .5f, .65f); b.colors = colors;
            Label("Label", r, new Vector2(.5f,.5f), size - new Vector2(10, 6), Vector2.zero, title, 20);
            if (action != null) UnityEventTools.AddPersistentListener(b.onClick, action); return b;
        }
        static void BuildHud(Transform root, FactorySession session, TextMeshPro board)
        {
            var g = Object("Factory HUD", root, Vector3.zero);
            var canvas = g.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = g.AddComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1600, 900); scaler.matchWidthOrHeight = .5f;
            g.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var hud = g.AddComponent<FactoryHUD>(); hud.session = session; hud.worldBoard = board;
            var safe = Rect("Safe Area", g.transform, Vector2.zero, Vector2.zero, Vector2.zero); Stretch(safe); hud.safeArea = safe;
            var controls = Rect("Gameplay Controls", safe, Vector2.zero, Vector2.zero, Vector2.zero); Stretch(controls); hud.controls = controls.gameObject;
            var look = Rect("Look Touchpad", controls, Vector2.zero, Vector2.zero, Vector2.zero); Stretch(look); look.anchorMin = new Vector2(.35f, 0);
            Panel(look, Color.clear, true); var area = look.gameObject.AddComponent<FactoryTouchArea>(); area.input = session.player.input;
            var top = Rect("Top Bar", controls, new Vector2(.5f, 1), new Vector2(1520, 82), new Vector2(0, -58)); Panel(top, new Color(.015f, .04f, .065f, .88f));
            hud.money = Label("Money", top, new Vector2(0,.5f), new Vector2(250, 60), new Vector2(145,0), "$0", 40);
            Label("Factory Title", top, new Vector2(.5f,.5f), new Vector2(550, 50), Vector2.zero, "CAN 'EM ALL  /  FACTORY SHIFT", 25);
            hud.timer = Label("Timer", top, new Vector2(1,.5f), new Vector2(340, 60), new Vector2(-185,0), "SHIFT 01  01:20", 28);
            hud.objective = Label("Objective", controls, new Vector2(.5f, 1), new Vector2(1300, 45), new Vector2(0,-126), "", 20);
            hud.stats = Label("Stats", controls, new Vector2(.5f, 1), new Vector2(1000, 32), new Vector2(0,-165), "", 17);
            Label("Reticle", controls, new Vector2(.5f,.5f), new Vector2(40,40), Vector2.zero, "+", 24);
            hud.prompt = Label("Context Prompt", controls, new Vector2(.5f,0), new Vector2(850,50), new Vector2(0,75), "", 20);
            var stam = Rect("Stamina Back", controls, new Vector2(0,0), new Vector2(265,18), new Vector2(180,56)); Panel(stam, new Color(.02f,.05f,.08f,.9f));
            var fill = Rect("Stamina Fill", stam, Vector2.zero, Vector2.zero, Vector2.zero); Stretch(fill);
            hud.stamina = Panel(fill, new Color(.15f,.95f,.8f)); hud.stamina.type = UnityEngine.UI.Image.Type.Filled; hud.stamina.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            hud.stamina.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Label("Stamina Label", controls, Vector2.zero, new Vector2(260,30), new Vector2(180,85), "STAMINA", 16);
            var joy = Rect("Move Joystick", controls, Vector2.zero, new Vector2(190,190), new Vector2(180,210)); Panel(joy,new Color(.06f,.13f,.17f,.5f),true);
            var joyArea = joy.gameObject.AddComponent<FactoryTouchArea>(); joyArea.input = session.player.input; joyArea.isJoystick = true;
            joyArea.knob = Rect("Knob",joy,new Vector2(.5f,.5f),new Vector2(68,68),Vector2.zero); Panel(joyArea.knob,new Color(.25f,.8f,.75f,.7f));
            hud.punch = Button("Punch",controls,new Vector2(1,0),new Vector2(-130,210),new Vector2(150,100),"PUNCH",session.player.PunchButton);
            hud.throwing = Button("Throw",controls,new Vector2(1,0),new Vector2(-130,210),new Vector2(150,100),"THROW",session.player.Throw);
            hud.grab = Button("Grab Place",controls,new Vector2(1,0),new Vector2(-310,170),new Vector2(150,85),"GRAB",session.player.Interact);
            hud.drop = Button("Drop",controls,new Vector2(1,0),new Vector2(-140,95),new Vector2(130,65),"DROP",session.player.Drop);
            hud.rotate = Button("Rotate",controls,new Vector2(1,0),new Vector2(-310,75),new Vector2(140,65),"ROTATE",session.player.RotateButton);
            Button("Jump",controls,new Vector2(1,0),new Vector2(-130,340),new Vector2(130,65),"JUMP",session.player.input.Jump);
            var upgrade = Rect("Upgrade Screen",safe,Vector2.zero,Vector2.zero,Vector2.zero); Stretch(upgrade); Panel(upgrade,new Color(.015f,.08f,.09f,.98f),true); hud.upgradePanel = upgrade.gameObject;
            Label("Upgrade Title",upgrade,new Vector2(.5f,1),new Vector2(1000,80),new Vector2(0,-85),"FACTORY UPGRADES",42);
            hud.upgradeMoney = Label("Upgrade Balance",upgrade,new Vector2(.5f,1),new Vector2(900,50),new Vector2(0,-152),"",25);
            hud.upgradeButtons = new UnityEngine.UI.Button[session.upgrades.Length]; hud.upgradeLabels = new TextMeshProUGUI[session.upgrades.Length];
            for (int i=0;i<session.upgrades.Length;i++)
            {
                var b=Button("Upgrade "+session.upgrades[i].id,upgrade,new Vector2(.5f,.5f),new Vector2((i%3-1)*430,150-(i/3)*165),new Vector2(400,145),"",null);
                var action=b.gameObject.AddComponent<FactoryUpgradeButton>(); action.session=session; action.upgrade=session.upgrades[i];
                UnityEventTools.AddPersistentListener(b.onClick,action.Buy);
                hud.upgradeButtons[i]=b; hud.upgradeLabels[i]=b.GetComponentInChildren<TextMeshProUGUI>(); hud.upgradeLabels[i].fontSize=23;
            }
            Button("Next Shift",upgrade,new Vector2(1,0),new Vector2(-220,85),new Vector2(350,80),"START NEXT SHIFT",session.NextShiftButton);
            Label("Upgrade Hint",upgrade,new Vector2(.5f,0),new Vector2(850,45),new Vector2(-150,45),"Unlock Steel Fist first. Progress saves automatically.",18);
            upgrade.gameObject.SetActive(false);
            var events = Object("Factory EventSystem",root,Vector3.zero); events.AddComponent<UnityEngine.EventSystems.EventSystem>(); events.AddComponent<InputSystemUIInputModule>();
        }
    }
}
