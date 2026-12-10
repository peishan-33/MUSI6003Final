using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Supermarket
{
    /// <summary>One stop on the opening tour: a shelf, how to get there, and what it sounds like.</summary>
    [Serializable]
    public class TourStation
    {
        public string name;
        public Rect rect;               // footprint of the shelf, in (x, z)
        public string goText;           // shown while walking there
        public AudioClip guideClip;     // loops on the shelf while walking there
        public AudioClip[] pickClips;   // played in order when taking an item
        public AudioClip[] putClips;    // played in order when putting it back
        public Vector3[] customerSpots; // where a customer stands to use this shelf
    }

    /// <summary>
    /// Opening: start outside, learn the door, tour the four shelves (Space takes an item,
    /// Space again puts it back, so each shelf's sound is heard at its place), then follow
    /// the music to the checkout. Reaching the counter from any side snaps the player to
    /// the cashier's spot and locks movement.
    /// Tab switches between the black game screen and a top-down map for debugging.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public enum State { Outside, Tour, FindCounter, AtCounter }
        enum TourPhase { Walking, AwaitPick, AwaitPut, Busy }

        public PlayerController player;
        public AutoDoor door;
        public AudioSource beacon;      // music at the checkout
        public AudioSource guide;       // moves to whichever shelf is the current target
        public AudioSource ui;
        public AudioClip arriveClip;
        public TourStation[] stations;
        public Vector3 cashierSpot = StoreMap.CashierSpot;
        public Rect counter = StoreMap.Counter;
        // How close to a shelf or the counter, on any side, counts as having reached it.
        public float reach = 0.6f;
        public float shelfSoundHeight = 1.2f;
        public bool blind = true;

        public State Current { get; private set; }
        public event Action IntroFinished;

        [HideInInspector] public string hint = "";   // small line at the bottom of the screen

        string text = "";
        float textUntil = -1f;
        bool showKeys = true;
        int stationIndex;
        TourPhase phase;
        GUIStyle style;

        void Start()
        {
            Current = State.Outside;
            // Applied here as well as by the scene builder, so an already built scene picks it up.
            var room = FindFirstObjectByType<AudioReverbZone>();
            if (room != null) SpatialAudio.ConfigureRoom(room);
            door.Watch(player.transform);
            door.Opened += OnDoorOpened;
        }

        void OnDestroy()
        {
            if (door != null) door.Opened -= OnDoorOpened;
        }

        /// <summary>Shows a line of text in the middle of the screen; seconds < 0 keeps it up.</summary>
        public void Show(string message, float seconds)
        {
            showKeys = false;
            text = message;
            textUntil = seconds > 0f ? Time.time + seconds : -1f;
        }

        void OnDoorOpened()
        {
            if (Current != State.Outside) return;
            showKeys = false;
            text = "This is the door";
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) blind = !blind;
            bool space = kb != null && kb.spaceKey.wasPressedThisFrame;

            // Testing shortcut: Enter skips the walk-in and goes straight to the checkout.
            if (kb != null && kb.enterKey.wasPressedThisFrame && Current != State.AtCounter)
            {
                StopAllCoroutines();
                showKeys = false;
                if (guide != null) guide.Stop();
                Arrive();
                return;
            }

            Vector3 p = player.transform.position;
            switch (Current)
            {
                case State.Outside:
                    if (p.z > 0.3f)
                    {
                        showKeys = false;
                        if (stations != null && stations.Length > 0) StartStation(0);
                        else StartFindCounter();
                    }
                    break;

                case State.Tour:
                    UpdateTour(p, space);
                    break;

                case State.FindCounter:
                    if (Distance(counter, p) < reach) Arrive();
                    break;
            }

            if (textUntil > 0f && Time.time > textUntil)
            {
                text = "";
                textUntil = -1f;
            }
        }

        // ---------- tour ----------

        void StartStation(int index)
        {
            Current = State.Tour;
            stationIndex = index;
            phase = TourPhase.Walking;
            text = stations[index].goText;
            if (guide != null && stations[index].guideClip != null)
            {
                guide.clip = stations[index].guideClip;
                guide.loop = true;
                guide.Play();
            }
        }

        void UpdateTour(Vector3 p, bool space)
        {
            var st = stations[stationIndex];
            switch (phase)
            {
                case TourPhase.Walking:
                    // The guide sound sits on the shelf at the point nearest the player.
                    if (guide != null) guide.transform.position = Nearest(st.rect, p, shelfSoundHeight);
                    if (Distance(st.rect, p) < reach)
                    {
                        if (guide != null) guide.Stop();
                        phase = TourPhase.AwaitPick;
                        text = "Press SPACE to pick up";
                    }
                    break;

                case TourPhase.AwaitPick:
                    if (space) StartCoroutine(PlaySequence(st.pickClips, () =>
                    {
                        phase = TourPhase.AwaitPut;
                        text = "Press SPACE to put back";
                    }));
                    break;

                case TourPhase.AwaitPut:
                    if (space) StartCoroutine(PlaySequence(st.putClips, () =>
                    {
                        if (stationIndex + 1 < stations.Length) StartStation(stationIndex + 1);
                        else StartFindCounter();
                    }));
                    break;
            }
        }

        IEnumerator PlaySequence(AudioClip[] clips, Action then)
        {
            phase = TourPhase.Busy;
            text = "";
            if (clips != null)
            {
                foreach (var clip in clips)
                {
                    if (clip == null) continue;
                    if (guide != null) guide.PlayOneShot(clip);
                    yield return new WaitForSeconds(clip.length + 0.1f);
                }
            }
            yield return new WaitForSeconds(0.3f);
            then();
        }

        // ---------- checkout ----------

        void StartFindCounter()
        {
            Current = State.FindCounter;
            text = "Follow the sound\nto find the checkout";
            if (guide != null) guide.Stop();
            if (beacon != null) beacon.Play();
        }

        void Arrive()
        {
            Current = State.AtCounter;
            if (beacon != null) beacon.Stop();
            if (ui != null && arriveClip != null) ui.PlayOneShot(arriveClip);
            player.LockAt(cashierSpot);
            text = "Checkout";
            textUntil = Time.time + 2f;
            IntroFinished?.Invoke();
        }

        // ---------- geometry ----------

        public static Vector3 Nearest(Rect r, Vector3 p, float y)
        {
            return new Vector3(Mathf.Clamp(p.x, r.xMin, r.xMax), y, Mathf.Clamp(p.z, r.yMin, r.yMax));
        }

        static float Distance(Rect r, Vector3 p)
        {
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
            float dz = Mathf.Max(r.yMin - p.z, 0f, p.z - r.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ---------- screen ----------

        void OnGUI()
        {
            if (blind)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.alignment = TextAnchor.MiddleCenter;
                style.fontStyle = FontStyle.Bold;
                style.normal.textColor = Color.white;
            }
            style.fontSize = Mathf.Max(18, Screen.height / 12);
            if (showKeys)
                DrawKeys();
            else if (!string.IsNullOrEmpty(text))
                GUI.Label(new Rect(0, 0, Screen.width, Screen.height), text, style);

            if (!string.IsNullOrEmpty(hint))
            {
                int size = style.fontSize;
                style.fontSize = Mathf.Max(12, Screen.height / 30);
                GUI.Label(new Rect(0, Screen.height * 0.86f, Screen.width, Screen.height * 0.1f), hint, style);
                style.fontSize = size;
            }
        }

        // W above A S D, laid out like the keys on a keyboard.
        void DrawKeys()
        {
            float key = Screen.height / 8f;
            float gap = key * 0.15f;
            float cx = Screen.width * 0.5f;
            float top = Screen.height * 0.5f - key - gap;

            DrawKey(new Rect(cx - key * 0.5f, top, key, key), "W");
            float row = top + key + gap;
            DrawKey(new Rect(cx - key * 1.5f - gap, row, key, key), "A");
            DrawKey(new Rect(cx - key * 0.5f, row, key, key), "S");
            DrawKey(new Rect(cx + key * 0.5f + gap, row, key, key), "D");

            int size = style.fontSize;
            style.fontSize = Mathf.Max(14, Screen.height / 22);
            GUI.Label(new Rect(0, row + key + gap, Screen.width, key), "Move        Hold SHIFT to run", style);
            style.fontSize = size;
        }

        void DrawKey(Rect r, string letter)
        {
            float b = Mathf.Max(2f, r.width * 0.05f);
            GUI.color = Color.white;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b), Texture2D.whiteTexture);
            GUI.color = Color.white;
            int size = style.fontSize;
            style.fontSize = Mathf.RoundToInt(r.height * 0.5f);
            GUI.Label(r, letter, style);
            style.fontSize = size;
        }
    }
}
