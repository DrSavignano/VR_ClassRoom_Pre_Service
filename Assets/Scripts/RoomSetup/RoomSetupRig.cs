using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The teacher's body in the setup room: head, pointing hand, walking and turning.
    /// Uses the headset when there is one, and a normal first person camera otherwise.
    /// </summary>
    public class RoomSetupRig : MonoBehaviour
    {
        private const float WALK_SPEED = 1.8f;
        private const float RUN_SPEED = 3.6f;
        private const float TURN_STEP = 30f;
        private const float LOOK_SPEED = 2.5f;
        private const float DESKTOP_EYE_HEIGHT = 1.65f;

        private static readonly Bounds BODY = new Bounds(Vector3.zero, new Vector3(0.5f, 1.8f, 0.5f));

        private bool isVR;
        // Looking slightly down, at the floor where furniture goes
        private float pitch = 12;
        private LineRenderer laser;
        private Transform dot;

        public Transform Head { get; private set; }
        private Transform Hand { get; set; }

        public Ray Pointer { get { return new Ray(Hand.position, Hand.forward); } }

        /// <summary>At the back of the room, so the teacher sees all of it. In the middle of an odd-shaped one.</summary>
        public static Vector3 StartPosition(RoomShape room)
        {
            const float STEP_FORWARD = 0.4f;
            Vector3 back = room.KeepInside(room.Middle + Vector3.back * 100, 0, BODY) + Vector3.forward * STEP_FORWARD;
            return room.Contains(back) ? back : room.Middle;
        }

        public void Build(bool aIsVR)
        {
            isVR = aIsVR;

            if (isVR)
            {
                // OVRCameraRig adds its own cameras and hand anchors when it has none.
                OVRManager manager = gameObject.AddComponent<OVRManager>();
                OVRCameraRig rig = gameObject.AddComponent<OVRCameraRig>();
                manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
                Head = rig.centerEyeAnchor;
                Hand = rig.rightControllerAnchor;
                BuildHandle(rig.rightControllerAnchor);
                BuildHandle(rig.leftControllerAnchor);
                BuildLaser();
            }
            else
            {
                Head = new GameObject("Head").transform;
                Head.SetParent(transform, false);
                Head.localPosition = Vector3.up * DESKTOP_EYE_HEIGHT;
                Head.gameObject.AddComponent<Camera>();
                Head.gameObject.tag = "MainCamera";
                Hand = Head;
                Cursor.lockState = CursorLockMode.Locked;
            }

            Head.GetComponent<Camera>().nearClipPlane = 0.05f;
            Head.gameObject.AddComponent<AudioListener>();

            dot = BuildCube("Pointer Dot", transform, Vector3.one, new Material(Shader.Find("Sprites/Default")));
        }

        private void OnDestroy()
        {
            if (!isVR)
            {
                Cursor.lockState = CursorLockMode.None;
            }
        }

        public void Move(RoomSetupInput input, RoomShape room)
        {
            if (isVR)
            {
                if (input.BodyTurn != 0)
                {
                    transform.RotateAround(Head.position, Vector3.up, input.BodyTurn * TURN_STEP);
                }
            }
            else
            {
                pitch = Mathf.Clamp(pitch - input.Look.y * LOOK_SPEED, -80, 80);
                transform.Rotate(0, input.Look.x * LOOK_SPEED, 0);
                Head.localRotation = Quaternion.Euler(pitch, 0, 0);
            }

            if (input.Walk != Vector2.zero)
            {
                float yaw = Head.eulerAngles.y;
                Vector3 step = RoomShape.Direction(yaw + 90) * input.Walk.x + RoomShape.Direction(yaw) * input.Walk.y;
                Vector3 start = Head.position;
                float speed = input.Run ? RUN_SPEED : WALK_SPEED;
                Vector3 end = room.KeepInside(start + Vector3.ClampMagnitude(step, 1) * speed * Time.deltaTime, 0, BODY);
                transform.position += new Vector3(end.x - start.x, 0, end.z - start.z);
            }
        }

        public void HidePointer()
        {
            dot.gameObject.SetActive(false);
            if (laser != null)
            {
                laser.enabled = false;
            }
        }

        public void ShowPointer(Vector3 end, Color color)
        {
            dot.gameObject.SetActive(true);
            dot.position = end;
            dot.localScale = Vector3.one * 0.008f * Vector3.Distance(Hand.position, end);
            dot.GetComponent<MeshRenderer>().sharedMaterial.color = color;

            if (laser != null)
            {
                laser.enabled = true;
                laser.SetPosition(0, Hand.position);
                laser.SetPosition(1, end);
                laser.startColor = color;
                laser.endColor = color;
            }
        }

        private void BuildLaser()
        {
            laser = new GameObject("Laser").AddComponent<LineRenderer>();
            laser.transform.SetParent(transform, false);
            laser.material = new Material(Shader.Find("Sprites/Default"));
            laser.widthMultiplier = 0.006f;
            laser.positionCount = 2;
        }

        private static void BuildHandle(Transform anchor)
        {
            Material material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.15f, 0.17f, 0.2f) };
            BuildCube("Handle", anchor, new Vector3(0.03f, 0.03f, 0.12f), material);
        }

        private static Transform BuildCube(string name, Transform parent, Vector3 size, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cube.GetComponent<Collider>());
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localScale = size;
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
            return cube.transform;
        }
    }
}
