using System.Collections.Generic;
using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// Highlights items made of several meshes with different materials,
    /// and gives each mesh its own material back afterwards.
    /// </summary>
    public class MultiMeshHighlighter : PlacableItemHighlighter
    {
        protected readonly Dictionary<MeshRenderer, Material> ownMaterials = new Dictionary<MeshRenderer, Material>();

        protected virtual void Awake()
        {
            foreach (MeshRenderer mesh in GetComponentsInChildren<MeshRenderer>(true))
            {
                ownMaterials[mesh] = mesh.sharedMaterial;
            }
        }

        public override void HighlighNegative()
        {
            ShowOnAll(negativeHighlightMat);
        }

        public override void HighlighPositive()
        {
            ShowOnAll(positiveHighlightMat);
        }

        public override void DeHighlight()
        {
            foreach (KeyValuePair<MeshRenderer, Material> own in ownMaterials)
            {
                own.Key.sharedMaterial = own.Value;
            }
        }

        protected virtual void ShowOnAll(Material material)
        {
            foreach (MeshRenderer mesh in ownMaterials.Keys)
            {
                mesh.sharedMaterial = material;
            }
        }
    }
}
