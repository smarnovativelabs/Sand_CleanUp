using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BillBoard : MonoBehaviour
{
    public Transform playerCam;   // Assigned in the Inspector
    public Transform targetCam;

    public string counterCameraTag = "CounterCamera";
    bool counterTagInvalid;

    void Start()
    {
        ResolvePlayerCamera();
        targetCam = playerCam;
    }

    void ResolvePlayerCamera()
    {
        if (playerCam != null) return;
        Camera mainCam = Camera.main;
        if (mainCam != null)
            playerCam = mainCam.transform;
    }

    void Update()
    {
        ResolvePlayerCamera();

        // Default to player camera
        targetCam = playerCam;

        // Find all cameras tagged as CounterCamera (only if the tag exists in this project)
        if (!counterTagInvalid && !string.IsNullOrEmpty(counterCameraTag))
        {
            try
            {
                GameObject[] counterCameras = GameObject.FindGameObjectsWithTag(counterCameraTag);
                foreach (GameObject camObj in counterCameras)
                {
                    Camera cam = camObj.GetComponent<Camera>();
                    if (cam != null && cam.isActiveAndEnabled && cam.gameObject.activeInHierarchy)
                    {
                        targetCam = cam.transform;
                        break; // found an active counter camera, stop searching
                    }
                }
            }
            catch (UnityException)
            {
                counterTagInvalid = true;
            }
        }

        if (targetCam == null) return;

        transform.LookAt(targetCam);

        Vector3 targetAngle = transform.eulerAngles;
        targetAngle.x = 0;
        targetAngle.z = 0;
        transform.eulerAngles = targetAngle;
    }
}
