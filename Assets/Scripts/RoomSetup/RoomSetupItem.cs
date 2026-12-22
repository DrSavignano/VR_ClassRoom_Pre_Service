using System.Collections.Generic;
using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// What the setup room adds to a piece of furniture: its size, its category, and how it looks
    /// while it is in hand (a see-through preview) or pointed at (a bright outline).
    /// </summary>
    public class RoomSetupItem : MonoBehaviour
    {
        public enum Look { Normal, Fits, Blocked, PointedAt }

        private static readonly Dictionary<Mesh, Mesh> outlineMeshes = new Dictionary<Mesh, Mesh>();

        private readonly Dictionary<MeshRenderer, Material[]> ownMaterials = new Dictionary<MeshRenderer, Material[]>();
        private readonly List<GameObject> outlines = new List<GameObject>();
        private Look look = Look.Normal;

        public PlacableFactoryItem Item { get; private set; }
        public string Category { get; private set; }
        public Bounds Bounds { get; private set; }
        public Collider[] Colliders { get; private set; }

        public static RoomSetupItem Prepare(PlacableFactoryItem item, string category)
        {
            // Furniture must not tip over or slide while the teacher arranges the room.
            item.GetComponent<Rigidbody>().isKinematic = true;

            RoomSetupItem prepared = item.gameObject.AddComponent<RoomSetupItem>();
            prepared.Item = item;
            prepared.Category = category;
            prepared.Colliders = item.GetComponentsInChildren<Collider>();
            prepared.Bounds = Measure(item);
            return prepared;
        }

        public void Show(Look aLook)
        {
            if (look == aLook)
            {
                return;
            }
            look = aLook;

            RestoreMaterials();
            if (look == Look.Fits || look == Look.Blocked)
            {
                Material preview = Resources.Load<Material>(look == Look.Fits ? "RoomSetupLook/PreviewFits" : "RoomSetupLook/PreviewBlocked");
                foreach (MeshRenderer mesh in GetComponentsInChildren<MeshRenderer>())
                {
                    ownMaterials[mesh] = mesh.sharedMaterials;
                    Material[] previews = new Material[mesh.sharedMaterials.Length];
                    for (int i = 0; i < previews.Length; i++)
                    {
                        previews[i] = preview;
                    }
                    mesh.sharedMaterials = previews;
                }
            }

            if (look == Look.PointedAt)
            {
                AddOutlines();
            }
        }

        private void RestoreMaterials()
        {
            foreach (GameObject outline in outlines)
            {
                // Hidden first: a destroyed object still counts as a child until the frame ends.
                outline.SetActive(false);
                Destroy(outline);
            }
            outlines.Clear();

            foreach (KeyValuePair<MeshRenderer, Material[]> own in ownMaterials)
            {
                own.Key.sharedMaterials = own.Value;
            }
            ownMaterials.Clear();
        }

        private void AddOutlines()
        {
            Material material = Resources.Load<Material>("RoomSetupLook/Outline");
            foreach (MeshRenderer mesh in GetComponentsInChildren<MeshRenderer>())
            {
                GameObject outline = new GameObject("Outline");
                outline.transform.SetParent(mesh.transform, false);
                outline.AddComponent<MeshFilter>().sharedMesh = OutlineMesh(mesh.GetComponent<MeshFilter>().sharedMesh);
                MeshRenderer renderer = outline.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outlines.Add(outline);
            }
        }

        // The outline is the mesh pushed outward along its normals. Low poly models have separate normals
        // for each face, which would tear the outline open at the edges, so corners get a shared normal here.
        private static Mesh OutlineMesh(Mesh mesh)
        {
            if (!mesh.isReadable)
            {
                return mesh;
            }
            if (outlineMeshes.TryGetValue(mesh, out Mesh known) && known != null)
            {
                return known;
            }

            Vector3[] corners = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Dictionary<Vector3, Vector3> shared = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < corners.Length; i++)
            {
                shared.TryGetValue(corners[i], out Vector3 sum);
                shared[corners[i]] = sum + normals[i];
            }
            for (int i = 0; i < corners.Length; i++)
            {
                normals[i] = shared[corners[i]].normalized;
            }

            // One part, so one material covers it all.
            Mesh outline = new Mesh { name = mesh.name + " Outline", indexFormat = mesh.indexFormat };
            outline.vertices = corners;
            outline.normals = normals;
            outline.triangles = mesh.triangles;
            outlineMeshes[mesh] = outline;
            return outline;
        }

        private static Bounds Measure(PlacableFactoryItem item)
        {
            Bounds bounds = new Bounds();
            bool isFirst = true;
            Matrix4x4 toItem = item.transform.worldToLocalMatrix;

            foreach (MeshFilter mesh in item.GetComponentsInChildren<MeshFilter>())
            {
                Bounds own = mesh.sharedMesh.bounds;
                Matrix4x4 meshToItem = toItem * mesh.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = own.center + Vector3.Scale(own.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    corner = meshToItem.MultiplyPoint3x4(corner);
                    if (isFirst)
                    {
                        bounds = new Bounds(corner, Vector3.zero);
                        isFirst = false;
                    }
                    bounds.Encapsulate(corner);
                }
            }
            return bounds;
        }
    }
}
