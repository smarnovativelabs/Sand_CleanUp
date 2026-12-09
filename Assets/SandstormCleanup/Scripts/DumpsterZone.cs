using UnityEngine;
namespace SandstormCleanup
{
    public sealed class DumpsterZone : MonoBehaviour
    {
        public Transform outlet;
        public float radius=5;
        public bool Contains(Vector3 player)=>Vector2.Distance(new Vector2(player.x,player.z),new Vector2(transform.position.x,transform.position.z))<radius && Mathf.Abs(player.y-transform.position.y)<5;
    }
}
