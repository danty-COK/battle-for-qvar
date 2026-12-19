using UnityEngine;

namespace Qvar.Game
{
    /// <summary>Posun kamery (WASD, šipky, prostřední/pravé tlačítko myši) a zoom kolečkem.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        public Bounds Limits;
        public float MinSize = 3f;
        public float MaxSize = 9f;
        public float PanSpeed = 8f;

        private Camera _cam;
        private Vector3 _dragOrigin;
        private bool _dragging;

        private void Awake() => _cam = GetComponent<Camera>();

        public void CenterOn(Vector3 world)
        {
            transform.position = new Vector3(world.x, world.y, transform.position.z);
            Clamp();
        }

        private void LateUpdate()
        {
            var move = new Vector3(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"), 0f);
            transform.position += move * PanSpeed * _cam.orthographicSize / 6f * Time.unscaledDeltaTime;

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
                _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize - scroll * 0.6f, MinSize, MaxSize);

            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                _dragOrigin = _cam.ScreenToWorldPoint(Input.mousePosition);
                _dragging = true;
            }
            if (!Input.GetMouseButton(1) && !Input.GetMouseButton(2)) _dragging = false;
            if (_dragging)
            {
                Vector3 now = _cam.ScreenToWorldPoint(Input.mousePosition);
                transform.position += _dragOrigin - now;
            }
            Clamp();
        }

        private void Clamp()
        {
            if (Limits.size == Vector3.zero) return;
            var p = transform.position;
            p.x = Mathf.Clamp(p.x, Limits.min.x, Limits.max.x);
            p.y = Mathf.Clamp(p.y, Limits.min.y, Limits.max.y);
            transform.position = p;
        }
    }
}
