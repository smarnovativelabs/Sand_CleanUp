namespace RFPSFull {
﻿using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PickUpGun : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            if(PlayerWeapons.instance) PlayerWeapons.instance.AddGrenade(3);
            RFPSIntegration.Sound("PowersCollectingSound");
            this.gameObject.SetActive(false);
        }
    }
}

}