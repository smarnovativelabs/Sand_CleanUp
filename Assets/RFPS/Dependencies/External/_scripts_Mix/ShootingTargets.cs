namespace RFPSFull {
﻿using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShootingTargets : MonoBehaviour
{
    [Tooltip("Number of hitpoints for this character or body part.")]
    public float hitPoints = 100.0f;
    private float initialHitPoints;

    private void OnEnable()
    {
        initialHitPoints = hitPoints;
    }

    public void ApplyDamage(float damage)
    {
        if (hitPoints - damage > 0.0f) {
            hitPoints -= damage;
        } else {
            hitPoints = 0.0f;
        }
        if (hitPoints <= 0.0f) {
            Destroy(this.gameObject);
        }
    }
}

}