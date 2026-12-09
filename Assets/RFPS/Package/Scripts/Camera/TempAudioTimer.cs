namespace RFPSFull {
//TempAudioTimer.cs by Azuline Studios© All Rights Reserved
//deactivates temporary audio object after it finishes playing
using UnityEngine;
using System.Collections;

public class TempAudioTimer : MonoBehaviour {

	[HideInInspector]
	public AudioSource aSource;
	private GameObject obj;

	void Awake () {
		obj = transform.gameObject;
	}
	void LateUpdate() {
		if (aSource && !CanEmAll.FactoryAudioState.GameplayOn) { aSource.mute = true; aSource.Stop(); }
	}
	
	public IEnumerator DeactivateTimer(){
		yield return new WaitForSeconds(aSource.clip.length);
		obj.SetActive(false);
	}
}

}
