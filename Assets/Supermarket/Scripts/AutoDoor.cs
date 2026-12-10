using System;
using System.Collections.Generic;
using UnityEngine;

namespace Supermarket
{
    /// <summary>
    /// Automatic door. Opens, with its sound, when anything it watches comes close;
    /// closes again once everyone has moved away.
    /// </summary>
    public class AutoDoor : MonoBehaviour
    {
        public AudioSource source;
        public AudioClip openClip;
        public AudioClip closeClip;
        public Collider blocker;
        public GameObject panel;
        public float openDistance = 1.6f;
        public float unblockDelay = 0.5f;
        public float holdTime = 1.5f;

        public bool IsOpen { get; private set; }
        public event Action Opened;

        readonly List<Transform> watched = new List<Transform>();
        float openedAt;
        float lastNear;

        public void Watch(Transform t)
        {
            if (t != null && !watched.Contains(t)) watched.Add(t);
        }

        public void Unwatch(Transform t)
        {
            watched.Remove(t);
        }

        void Update()
        {
            bool near = false;
            for (int i = watched.Count - 1; i >= 0; i--)
            {
                if (watched[i] == null) { watched.RemoveAt(i); continue; }
                Vector3 d = watched[i].position - transform.position;
                d.y = 0f;
                if (d.magnitude < openDistance) near = true;
            }

            if (near)
            {
                lastNear = Time.time;
                if (!IsOpen) Open();
            }
            else if (IsOpen && Time.time - lastNear > holdTime)
            {
                Close();
            }

            // The way through clears a moment after the sound starts, so it is heard first.
            if (IsOpen && blocker != null && blocker.enabled && Time.time - openedAt > unblockDelay)
                blocker.enabled = false;
        }

        void Open()
        {
            IsOpen = true;
            openedAt = Time.time;
            if (source != null && openClip != null) source.PlayOneShot(openClip);
            if (panel != null) panel.SetActive(false);
            Opened?.Invoke();
        }

        void Close()
        {
            IsOpen = false;
            if (blocker != null) blocker.enabled = true;
            if (panel != null) panel.SetActive(true);
            if (source != null && closeClip != null) source.PlayOneShot(closeClip);
        }
    }
}
