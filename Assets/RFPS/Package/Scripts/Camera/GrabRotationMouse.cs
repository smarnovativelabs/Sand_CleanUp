namespace RFPSFull {
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GrabRotationMouse : MonoBehaviour
{
    float rotationSpeed = 10f;

    private void OnMouseDrag()
    {
        //float YRotation = Input.GetAxis("Mouse Y") * rotationSpeed;
        float XRotation = Input.GetAxis("Mouse X") * rotationSpeed;

        //this.gameObject.transform.Rotate(Vector3.right, YRotation);
        this.gameObject.transform.Rotate(Vector3.down, XRotation);
    }
}

}
