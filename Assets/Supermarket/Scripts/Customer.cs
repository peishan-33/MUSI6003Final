using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Supermarket
{
    /// <summary>
    /// A customer is only a set of moving sound sources: footsteps, a voice, and the item in their hand.
    /// What they do is decided by RoundManager.
    /// </summary>
    public class Customer : MonoBehaviour
    {
        public float speed = 1.8f;
        public float stepLength = 0.7f;
        public AudioSource feet;
        public AudioSource voice;
        public AudioSource hand;        // item sounds made by this customer
        public AudioClip[] stepClips;

        // Walking pace drifts: mostly normal, now and then noticeably slower or faster.
        public bool steady;             // true = keep the normal pace (walking with someone)
        public Vector2 paceInterval = new Vector2(2f, 5f);
        public Vector2 slowPace = new Vector2(0.55f, 0.7f);
        public Vector2 fastPace = new Vector2(1.35f, 1.6f);
        [Range(0f, 1f)] public float slowChance = 0.2f;
        [Range(0f, 1f)] public float fastChance = 0.2f;

        float pace = 1f;
        float paceTarget = 1f;
        float nextPaceChange;
        float sinceStep;
        int lastStep = -1;

        void Update()
        {
            if (steady)
            {
                paceTarget = 1f;
            }
            else if (Time.time >= nextPaceChange)
            {
                float r = Random.value;
                if (r < slowChance) paceTarget = Random.Range(slowPace.x, slowPace.y);
                else if (r < slowChance + fastChance) paceTarget = Random.Range(fastPace.x, fastPace.y);
                else paceTarget = Random.Range(0.9f, 1.1f);
                nextPaceChange = Time.time + Random.Range(paceInterval.x, paceInterval.y);
            }
            pace = Mathf.MoveTowards(pace, paceTarget, 0.8f * Time.deltaTime);
        }

        public IEnumerator WalkTo(Vector3 target)
        {
            target.y = transform.position.y;
            while ((transform.position - target).sqrMagnitude > 0.0004f)
            {
                Vector3 before = transform.position;
                transform.position = Vector3.MoveTowards(before, target, speed * pace * Time.deltaTime);
                sinceStep += (transform.position - before).magnitude;
                if (sinceStep >= stepLength)
                {
                    sinceStep = 0f;
                    Step();
                }
                yield return null;
            }
        }

        public IEnumerator WalkPath(List<Vector3> points)
        {
            foreach (var p in points) yield return WalkTo(p);
        }

        void Step()
        {
            if (feet == null || stepClips == null || stepClips.Length == 0) return;
            int i = Random.Range(0, stepClips.Length);
            if (stepClips.Length > 1 && i == lastStep) i = (i + 1) % stepClips.Length;
            lastStep = i;
            if (stepClips[i] != null) feet.PlayOneShot(stepClips[i]);
        }
    }
}
