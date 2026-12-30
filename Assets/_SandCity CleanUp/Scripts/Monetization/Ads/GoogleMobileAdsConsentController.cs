using GoogleMobileAds.Ump.Api;
using System;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

public class GoogleMobileAdsConsentController : MonoBehaviour
{
    public bool CanRequestAds => ConsentInformation.CanRequestAds();

    [SerializeField] Button _privacyButton;
    SynchronizationContext unityContext;

    void Awake() => unityContext = SynchronizationContext.Current;

    // UMP can complete on an Android worker thread, including on configuration errors.
    internal void OnUnityThread(Action action)
    {
        unityContext.Post(_ =>
        {
            if (this) action();
        }, null);
    }

    public void GatherConsent(Action<string> onComplete)
    {
        var request = new ConsentRequestParameters { TagForUnderAgeOfConsent = false };
        ConsentInformation.Update(request, error => OnUnityThread(() =>
        {
            if (error != null)
            {
                Complete(error, onComplete);
                return;
            }
            ConsentForm.LoadAndShowConsentFormIfRequired(
                result => OnUnityThread(() => Complete(result, onComplete)));
        }));
    }

    public void ShowPrivacyOptionsForm(Action<string> onComplete)
    {
        ConsentForm.ShowPrivacyOptionsForm(
            result => OnUnityThread(() => Complete(result, onComplete)));
    }

    void Complete(FormError error, Action<string> onComplete)
    {
        if (_privacyButton)
            _privacyButton.interactable = ConsentInformation.PrivacyOptionsRequirementStatus ==
                PrivacyOptionsRequirementStatus.Required;
        onComplete?.Invoke(error == null ? null : error.Message ?? "UMP request failed");
    }
}
