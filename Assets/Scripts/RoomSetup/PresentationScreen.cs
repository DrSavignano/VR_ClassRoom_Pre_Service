using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// Shows a slide deck on the large screen. Slides are the pictures in the Slides folder of the
    /// app's data, as made by PowerPoint's File > Export > PNG or JPEG.
    /// Without pictures, the screen keeps the instructions slide of its material.
    /// </summary>
    public class PresentationScreen : MonoBehaviour
    {
        private const string SLIDES_FOLDER = "Slides";
        private static readonly int MAIN_TEXTURE = Shader.PropertyToID("_MainTex");

        [SerializeField, Tooltip("Quad the slide is drawn on. Its size is the largest a slide can be")]
        protected MeshRenderer slideSurface = null;

        private List<string> slides = new List<string>();
        private int current = 0;
        private Vector3 surfaceSize;
        private Texture2D texture;

        public static string SlidesPath { get { return Path.Combine(Application.persistentDataPath, SLIDES_FOLDER); } }

        private void Start()
        {
            surfaceSize = slideSurface.transform.localScale;
            Directory.CreateDirectory(SlidesPath);
            slides = FindSlides(Directory.GetFiles(SlidesPath));
            ShowSlide(0);
        }

        private void OnDestroy()
        {
            Destroy(texture);
        }

        public void NextSlide()
        {
            ShowSlide(current + 1);
        }

        public void PreviousSlide()
        {
            ShowSlide(current - 1);
        }

        /// <summary>
        /// Keeps the pictures and sorts them as PowerPoint numbers them: Slide2 before Slide10.
        /// </summary>
        public static List<string> FindSlides(IEnumerable<string> files)
        {
            List<string> found = new List<string>();
            foreach (string file in files)
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (extension == ".png" || extension == ".jpg" || extension == ".jpeg")
                {
                    found.Add(file);
                }
            }
            found.Sort((a, b) => string.Compare(SortKey(a), SortKey(b), StringComparison.OrdinalIgnoreCase));
            return found;
        }

        private static string SortKey(string file)
        {
            return Regex.Replace(Path.GetFileNameWithoutExtension(file), "[0-9]+", number => number.Value.PadLeft(8, '0'));
        }

        private void ShowSlide(int index)
        {
            if (slides.Count == 0)
            {
                return;
            }
            current = Mathf.Clamp(index, 0, slides.Count - 1);

            // One texture is reused, so a long deck does not fill the headset's memory.
            if (texture == null)
            {
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            }
            if (!texture.LoadImage(File.ReadAllBytes(slides[current])))
            {
                Debug.LogWarning("Could not read slide " + slides[current]);
                return;
            }

            float slideShape = (float)texture.width / texture.height;
            float surfaceShape = surfaceSize.x / surfaceSize.y;
            slideSurface.transform.localScale = slideShape > surfaceShape
                ? new Vector3(surfaceSize.x, surfaceSize.x / slideShape, 1)
                : new Vector3(surfaceSize.y * slideShape, surfaceSize.y, 1);

            MaterialPropertyBlock properties = new MaterialPropertyBlock();
            properties.SetTexture(MAIN_TEXTURE, texture);
            slideSurface.SetPropertyBlock(properties);
        }
    }
}
