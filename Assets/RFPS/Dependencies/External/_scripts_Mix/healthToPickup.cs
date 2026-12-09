namespace RFPSFull {
﻿using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class healthToPickup : MonoBehaviour
{
    private Transform myTransform;
    private FPSPlayer FPSPlayerComponent;
    [Tooltip("Amount of health this pickup should restore on use.")]
    public float healthToAdd = 50.0f;
    void Start()
    {
        myTransform = transform;//manually set transform for efficiency
        FPSPlayerComponent = Camera.main.transform.GetComponent<CameraControl>().playerObj.GetComponent<FPSPlayer>();
    }
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            FPSPlayerComponent.HealPlayer(healthToAdd);
            RFPSIntegration.Sound("PowersCollectingSound");
            this.gameObject.SetActive(false);
        }
    }
}

}