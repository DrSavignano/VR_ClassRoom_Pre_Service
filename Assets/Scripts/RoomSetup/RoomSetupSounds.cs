using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The sounds of the setup room, from Resources/RoomSetupSounds.
    /// </summary>
    public class RoomSetupSounds : MonoBehaviour
    {
        private AudioSource source;

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = 0.5f;
        }

        public void Browse() { Play("Browse"); }
        public void Open() { Play("Open"); }
        public void Close() { Play("Close"); }
        public void PickUp() { Play("PickUp"); }
        public void Place() { Play("Place"); }
        public void Store() { Play("Store"); }
        public void Blocked() { Play("Blocked"); }

        private void Play(string sound)
        {
            AudioClip clip = Resources.Load<AudioClip>("RoomSetupSounds/" + sound);
            if (clip != null)
            {
                source.PlayOneShot(clip);
            }
        }
    }
}
