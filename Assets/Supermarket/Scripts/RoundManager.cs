using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Supermarket
{
    public enum CustomerType
    {
        Paid,       // takes items, pays for all of them           -> let go
        PutBack,    // takes an item, puts it back, leaves          -> let go
        Hid,        // takes two items, hides one, pays for the other -> stop
        NoPay,      // takes an item, walks straight out            -> stop
        Pair        // two friends shop apart, pay together         -> let go
    }

    /// <summary>
    /// Runs the game once the player is at the checkout. Each round is one visit:
    /// the customer (or pair) acts out their type in sound, then waits at the door
    /// until the player presses J (let go) or K (stop).
    /// </summary>
    public class RoundManager : MonoBehaviour
    {
        enum Decision { None, LetGo, Stop }

        public GameFlow flow;
        public AutoDoor door;
        public AudioSource counterSound;    // on the counter, in front of the cashier
        public AudioSource baggingSound;    // on the bagging area
        public AudioSource ui;

        public AudioClip[] customerSteps;
        public AudioClip[] counterItemClips;    // item set down on the counter / into a bag
        public AudioClip[] baggingClips;        // item going into the bag after paying, picked at random
        public AudioClip scanClip;
        public AudioClip payClip;
        public AudioClip hideClip;              // item pushed into a bag: the same for every item
        [Range(0f, 1f)] public float hideVolume = 0.7f;    // 1 = as recorded
        public AudioClip waitingClip;           // customer has stopped at the door, waiting
        public AudioClip correctClip;
        public AudioClip wrongClip;
        public AudioClip[] talkA;               // nonsense speech, first voice
        public AudioClip[] talkB;               // nonsense speech, second voice
        public Material customerMaterial;

        // One entry per round.
        public CustomerType[] rounds =
        {
            CustomerType.Paid, CustomerType.PutBack, CustomerType.NoPay, CustomerType.Hid, CustomerType.Pair
        };

        // Places away from every shelf where an item can be hidden (x, z).
        public Vector2[] hidePoints = { new Vector2(7f, 11.5f), new Vector2(17f, 11.5f) };

        public float talkOutsideTime = 4.5f;    // the pair is heard through the closed door this long
        public float talkInsideTime = 3f;       // and this long inside before they split up

        [Range(0f, 1f)] public float pairHideChance = 0.5f;   // how often one of the pair hides an item

        // Hid round: the customer takes two items, hides one and pays for the other,
        // so the route looks like an honest one and only the bag sound gives them away.
        // Off = the earlier version: one item, hidden, then straight to the door.
        public bool hiderPays = true;

        // Play the rounds in a different order every game.
        public bool shuffleRounds = true;

        // Paid round: how often the customer also stops on the open floor on the way to the
        // checkout without hiding anything, so that going there is not by itself a sign of guilt.
        [Range(0f, 1f)] public float paidDetourChance = 0.5f;
        // The stop is skipped when it would add more than this many metres of walking.
        public float maxDetour = 8f;

        public Vector2 callGap = new Vector2(4f, 8f);          // pause between call-outs while the pair is apart

        const float Side = 0.45f;               // half the gap between two people walking together

        Decision decision;
        bool accepting;
        bool chatting;
        bool pairHid;
        bool calling;
        int lastBagging = -1;
        float nextCall;

        void Start()
        {
            flow.IntroFinished += OnIntroFinished;
        }

        void OnDestroy()
        {
            if (flow != null) flow.IntroFinished -= OnIntroFinished;
        }

        void OnIntroFinished()
        {
            StartCoroutine(RunGame());
        }

        void Update()
        {
            if (!accepting || decision != Decision.None) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.jKey.wasPressedThisFrame) decision = Decision.LetGo;
            else if (kb.kKey.wasPressedThisFrame) decision = Decision.Stop;
        }

        // ---------- game ----------

        IEnumerator RunGame()
        {
            yield return new WaitForSeconds(2.5f);
            flow.Show("Stop anyone who hides an item\nor leaves without paying", 5f);
            yield return new WaitForSeconds(5.5f);
            flow.Show("J  let go        K  stop", 3f);
            yield return new WaitForSeconds(3.5f);

            var order = new List<CustomerType>(rounds);
            if (shuffleRounds)
            {
                for (int i = order.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    var t = order[i]; order[i] = order[j]; order[j] = t;
                }
            }

            int correct = 0;
            for (int i = 0; i < order.Count; i++)
            {
                flow.Show("Round " + (i + 1), 2f);
                yield return new WaitForSeconds(2.5f);

                bool ok = false;
                yield return RunRound(order[i], r => ok = r);
                if (ok) correct++;
                yield return new WaitForSeconds(1.5f);
            }

            flow.hint = "";
            flow.Show("Game complete\n" + correct + " / " + rounds.Length, -1f);
        }

        IEnumerator RunRound(CustomerType type, System.Action<bool> result)
        {
            var customers = new List<Customer>();
            Coroutine chat = null;

            // Everything happens first; the customers end up waiting in front of the door.
            if (type == CustomerType.Pair)
            {
                customers.Add(SpawnCustomer(-Side));
                customers.Add(SpawnCustomer(Side));
                chat = StartCoroutine(Chat(customers[0], customers[1]));
                yield return ActPair(customers[0], customers[1]);
            }
            else
            {
                customers.Add(SpawnCustomer(0f));
                yield return Act(customers[0], type);
            }

            // Only now does the cashier decide.
            // A sound from where they stand says they are waiting, and the choice pops up.
            if (waitingClip != null) customers[0].feet.PlayOneShot(waitingClip);
            decision = Decision.None;
            accepting = true;
            flow.Show("J  let go        K  stop", -1f);
            while (decision == Decision.None) yield return null;
            accepting = false;
            flow.Show("", -1f);

            if (decision == Decision.LetGo)
            {
                // The door opens for them and closes behind them.
                chatting = customers.Count > 1;
                var walks = new List<IEnumerator>();
                for (int i = 0; i < customers.Count; i++)
                    walks.Add(customers[i].WalkTo(Beside(StoreMap.DoorOutside, customers.Count > 1 ? (i == 0 ? -Side : Side) : 0f)));
                yield return Together(walks);
                yield return new WaitForSeconds(door.holdTime + 1.2f);
            }

            chatting = false;
            calling = false;
            if (chat != null) StopCoroutine(chat);
            foreach (var c in customers)
            {
                door.Unwatch(c.transform);
                Destroy(c.gameObject);
            }

            bool guilty = type == CustomerType.Hid || type == CustomerType.NoPay || (type == CustomerType.Pair && pairHid);
            bool stopped = decision == Decision.Stop;
            bool ok = guilty == stopped;

            if (ui != null) ui.PlayOneShot(ok ? correctClip : wrongClip);
            flow.Show((ok ? "Correct\n" : "Wrong\n") + (type == CustomerType.Pair && pairHid ? "One of them hid an item" : Reason(type)), 3f);
            yield return new WaitForSeconds(3f);
            result(ok);
        }

        static string Reason(CustomerType type)
        {
            switch (type)
            {
                case CustomerType.Paid: return "Paid for everything";
                case CustomerType.PutBack: return "Put the item back";
                case CustomerType.Hid: return "Hid an item";
                case CustomerType.Pair: return "They paid for everything together";
                default: return "Left without paying";
            }
        }

        // ---------- what one customer does ----------

        IEnumerator Act(Customer c, CustomerType type)
        {
            yield return c.WalkTo(StoreMap.DoorInside);

            bool paysAfterHiding = type == CustomerType.Hid && hiderPays;
            // A paying customer who will also stop on the open floor takes at most two items,
            // so the round does not run long.
            bool detour = type == CustomerType.Paid && Random.value < paidDetourChance;
            int items = type == CustomerType.Paid ? Random.Range(1, detour ? 3 : 4) : paysAfterHiding ? 2 : 1;
            // Which pick the hiding follows: sometimes between the two shelves, sometimes after both.
            int hideAfter = paysAfterHiding ? Random.Range(0, items) : -1;
            var visits = new List<int>();
            for (int i = 0; i < items; i++)
            {
                int index = Random.Range(0, flow.stations.Length);
                if (visits.Count > 0 && index == visits[visits.Count - 1]) index = (index + 1) % flow.stations.Length;
                visits.Add(index);
            }

            TourStation last = null;
            Vector3 lastShelfPoint = Vector3.zero;
            for (int v = 0; v < visits.Count; v++)
            {
                last = flow.stations[visits[v]];
                yield return PickFrom(c, last, p => lastShelfPoint = p);
                if (v == hideAfter) yield return Hide(c);
            }

            switch (type)
            {
                case CustomerType.Paid:
                    if (detour) yield return PauseOnOpenFloor(c);
                    yield return PayAtCounter(c, items);
                    break;

                case CustomerType.PutBack:
                    yield return new WaitForSeconds(1.5f);
                    yield return Play(c.hand, lastShelfPoint, last.putClips);
                    yield return new WaitForSeconds(0.6f);
                    break;

                case CustomerType.Hid:
                    if (paysAfterHiding) yield return PayAtCounter(c, items - 1);
                    else yield return Hide(c);
                    break;

                case CustomerType.NoPay:
                    break;
            }

            // Walk to the door and stop there, waiting to be let out.
            yield return c.WalkPath(Route(c.transform.position, StoreMap.DoorWaiting));
        }

        // ---------- what a pair does ----------

        IEnumerator ActPair(Customer a, Customer b)
        {
            // They are already talking outside: heard through the closed door.
            a.steady = b.steady = true;
            chatting = true;
            yield return new WaitForSeconds(talkOutsideTime);

            // The door opens and the same voices are suddenly clear.
            yield return Together(a.WalkTo(Beside(StoreMap.DoorInside, -Side)), b.WalkTo(Beside(StoreMap.DoorInside, Side)));
            yield return new WaitForSeconds(talkInsideTime);

            // They split up, wander, and each takes things from different shelves.
            chatting = false;
            a.steady = b.steady = false;
            // While apart they still call out to each other across the store now and then.
            calling = true;
            nextCall = Time.time + Random.Range(2f, 4f);

            var order = new List<int>();
            for (int i = 0; i < flow.stations.Length; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int t = order[i]; order[i] = order[j]; order[j] = t;
            }
            int half = order.Count / 2;
            var forA = order.GetRange(0, half);
            var forB = order.GetRange(half, order.Count - half);
            // The last shelf on each list is only walked past, so each of them takes one item fewer than they visit.
            int itemsA = Mathf.Max(1, forA.Count - 1), itemsB = Mathf.Max(1, forB.Count - 1);
            if (Random.value < 0.5f) itemsA = forA.Count;
            else itemsB = forB.Count;

            // Sometimes one of them quietly hides one of their items while they are apart.
            pairHid = Random.value < pairHideChance;
            bool aHides = pairHid && Random.value < 0.5f, bHides = pairHid && !aHides;
            yield return Together(Shop(a, forA, itemsA, -Side, aHides), Shop(b, forB, itemsB, Side, bHides));

            // Back together at the checkout: they talk again and pay for everything at once.
            calling = false;
            a.steady = b.steady = true;
            chatting = true;
            yield return Together(a.WalkTo(Beside(StoreMap.CustomerAtCounter, -Side)), b.WalkTo(Beside(StoreMap.CustomerAtCounter, Side)));
            yield return Checkout(itemsA + itemsB - (pairHid ? 1 : 0));
            yield return Together(a.WalkTo(Beside(StoreMap.CheckoutApproach, -Side)), b.WalkTo(Beside(StoreMap.CheckoutApproach, Side)));
            yield return Together(
                a.WalkPath(Route(a.transform.position, Beside(StoreMap.DoorWaiting, -Side))),
                b.WalkPath(Route(b.transform.position, Beside(StoreMap.DoorWaiting, Side))));
            chatting = false;
        }

        // Visit every shelf on the list, taking an item from the first `items` of them,
        // then go and wait next to the checkout.
        IEnumerator Shop(Customer c, List<int> visits, int items, float side, bool hides)
        {
            for (int i = 0; i < visits.Count; i++)
            {
                var station = flow.stations[visits[i]];
                if (i < items)
                {
                    yield return PickFrom(c, station, null);
                }
                else
                {
                    Vector3 spot = station.customerSpots[Random.Range(0, station.customerSpots.Length)];
                    yield return c.WalkPath(Route(c.transform.position, spot));
                    yield return new WaitForSeconds(Random.Range(1f, 2.5f));
                }
            }
            if (hides) yield return Hide(c);
            yield return c.WalkPath(Route(c.transform.position, Beside(StoreMap.CheckoutApproach, side)));
        }

        // ---------- shared actions ----------

        IEnumerator PickFrom(Customer c, TourStation station, System.Action<Vector3> where)
        {
            Vector3 spot = station.customerSpots[Random.Range(0, station.customerSpots.Length)];
            yield return c.WalkPath(Route(c.transform.position, spot));
            yield return new WaitForSeconds(0.7f);
            Vector3 point = GameFlow.Nearest(station.rect, spot, flow.shelfSoundHeight);
            if (where != null) where(point);
            yield return Play(c.hand, point, station.pickClips);
            yield return new WaitForSeconds(0.8f);
        }

        // Walk to an open spot away from every shelf and push the item into a bag.
        // One bag sound for every kind of item: where it happens is what gives it away.
        IEnumerator Hide(Customer c)
        {
            Vector2 h = hidePoints[Random.Range(0, hidePoints.Length)];
            Vector3 hide = new Vector3(h.x, 0f, h.y);
            yield return c.WalkPath(Route(c.transform.position, hide));
            yield return new WaitForSeconds(0.6f);
            yield return Play(c.hand, hide + Vector3.up * 1.0f, new[] { hideClip }, hideVolume);
            yield return new WaitForSeconds(0.6f);
        }

        // Same stop as Hide, at whichever open spot is least out of the way, but with no bag sound.
        IEnumerator PauseOnOpenFloor(Customer c)
        {
            Vector3 from = c.transform.position;
            float direct = Length(from, Route(from, StoreMap.CheckoutApproach));
            float best = float.MaxValue;
            Vector3 spot = from;
            foreach (var h in hidePoints)
            {
                Vector3 p = new Vector3(h.x, 0f, h.y);
                float extra = Length(from, Route(from, p)) + Length(p, Route(p, StoreMap.CheckoutApproach)) - direct;
                if (extra < best) { best = extra; spot = p; }
            }
            if (best > maxDetour) yield break;

            yield return c.WalkPath(Route(from, spot));
            yield return new WaitForSeconds(Random.Range(1.0f, 1.6f));
        }

        static float Length(Vector3 from, List<Vector3> path)
        {
            float d = 0f;
            foreach (var p in path)
            {
                d += Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(p.x, 0f, p.z));
                from = p;
            }
            return d;
        }

        IEnumerator PayAtCounter(Customer c, int items)
        {
            yield return c.WalkPath(Route(c.transform.position, StoreMap.CheckoutApproach));
            yield return c.WalkTo(StoreMap.CustomerAtCounter);
            yield return Checkout(items);
            yield return c.WalkTo(StoreMap.CheckoutApproach);
        }

        IEnumerator Checkout(int items)
        {
            for (int i = 0; i < items; i++)
            {
                yield return new WaitForSeconds(0.5f);
                counterSound.PlayOneShot(Pick(counterItemClips));
                yield return new WaitForSeconds(0.45f);
                counterSound.PlayOneShot(scanClip);
            }
            yield return new WaitForSeconds(0.9f);
            counterSound.PlayOneShot(payClip);
            yield return new WaitForSeconds(0.9f);
            for (int i = 0; i < items; i++)
            {
                var bag = NextBagging();
                if (bag == null) continue;
                baggingSound.PlayOneShot(bag);
                yield return new WaitForSeconds(bag.length + 0.1f);
            }
        }

        // Side by side (`chatting`) the two take turns without stopping.
        // Apart (`calling`) one calls out, the other answers, then both go quiet for a while.
        IEnumerator Chat(Customer a, Customer b)
        {
            bool first = true;
            while (true)
            {
                if (chatting)
                {
                    yield return Say(first ? a : b, first ? talkA : talkB);
                    first = !first;
                }
                else if (calling && Time.time >= nextCall)
                {
                    bool aStarts = Random.value < 0.5f;
                    yield return Say(aStarts ? a : b, aStarts ? talkA : talkB);
                    if (calling) yield return Say(aStarts ? b : a, aStarts ? talkB : talkA);
                    nextCall = Time.time + Random.Range(callGap.x, callGap.y);
                }
                else
                {
                    yield return null;
                }
            }
        }

        IEnumerator Say(Customer speaker, AudioClip[] clips)
        {
            var clip = Pick(clips);
            if (clip == null || speaker.voice == null) { yield return null; yield break; }
            speaker.voice.pitch = Random.Range(0.94f, 1.06f);
            speaker.voice.clip = clip;
            speaker.voice.Play();
            yield return new WaitForSeconds(clip.length / speaker.voice.pitch + Random.Range(0.15f, 0.45f));
        }

        IEnumerator Together(params IEnumerator[] routines)
        {
            return Together((IList<IEnumerator>)routines);
        }

        IEnumerator Together(IList<IEnumerator> routines)
        {
            int running = routines.Count;
            foreach (var r in routines) StartCoroutine(Then(r, () => running--));
            while (running > 0) yield return null;
        }

        static IEnumerator Then(IEnumerator routine, System.Action done)
        {
            yield return routine;
            done();
        }

        static Vector3 Beside(Vector3 p, float side)
        {
            return new Vector3(p.x + side, p.y, p.z);
        }

        IEnumerator Play(AudioSource source, Vector3 position, AudioClip[] clips, float volume = 1f)
        {
            source.transform.position = position;
            foreach (var clip in clips)
            {
                if (clip == null) continue;
                source.PlayOneShot(clip, volume);
                yield return new WaitForSeconds(clip.length + 0.1f);
            }
        }

        // Random, but never the same recording twice in a row.
        AudioClip NextBagging()
        {
            if (baggingClips == null || baggingClips.Length == 0) return Pick(counterItemClips);
            int i = Random.Range(0, baggingClips.Length);
            if (baggingClips.Length > 1 && i == lastBagging) i = (i + 1) % baggingClips.Length;
            lastBagging = i;
            return baggingClips[i];
        }

        static AudioClip Pick(AudioClip[] clips)
        {
            return clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];
        }

        Customer SpawnCustomer(float side)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Customer";
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.6f;
            go.transform.position = Beside(StoreMap.DoorOutside, side) + Vector3.up * 0.3f;
            if (customerMaterial != null) go.GetComponent<Renderer>().sharedMaterial = customerMaterial;

            var c = go.AddComponent<Customer>();
            c.feet = Source(go, true);
            c.stepClips = customerSteps;

            // Voice at head height; like the footsteps, it is muffled while the closed door is in the way.
            var head = new GameObject("Voice");
            head.transform.SetParent(go.transform, false);
            head.transform.position = go.transform.position + Vector3.up * 1.2f;
            c.voice = Source(head, true);

            var hand = new GameObject("Item");
            hand.transform.SetParent(go.transform, false);
            c.hand = Source(hand, false);

            door.Watch(go.transform);
            return c;
        }

        AudioSource Source(GameObject go, bool throughDoor)
        {
            var s = go.AddComponent<AudioSource>();
            SpatialAudio.Configure(s);
            if (throughDoor) go.AddComponent<DoorMuffle>().door = door;
            return s;
        }

        // ---------- walking around the checkout ----------

        // Customers never cut across the counter, the bagging area or the cashier.
        static Rect Keepout
        {
            get
            {
                Rect a = StoreMap.Counter, b = StoreMap.Bagging;
                const float m = 1.4f;
                return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin) - m, Mathf.Min(a.yMin, b.yMin) - m - 0.8f,
                                       Mathf.Max(a.xMax, b.xMax) + m, Mathf.Max(a.yMax, b.yMax) + m);
            }
        }

        static List<Vector3> Route(Vector3 from, Vector3 to)
        {
            var path = new List<Vector3>();
            Rect k = Keepout;
            if (Clear(from, to, k)) { path.Add(to); return path; }

            const float e = 0.2f;
            var corners = new[]
            {
                new Vector3(k.xMin - e, 0f, k.yMin - e), new Vector3(k.xMax + e, 0f, k.yMin - e),
                new Vector3(k.xMax + e, 0f, k.yMax + e), new Vector3(k.xMin - e, 0f, k.yMax + e),
            };

            float best = float.MaxValue;
            foreach (var c in corners)
            {
                if (!Clear(from, c, k) || !Clear(c, to, k)) continue;
                float d = Vector3.Distance(from, c) + Vector3.Distance(c, to);
                if (d < best) { best = d; path.Clear(); path.Add(c); path.Add(to); }
            }
            if (path.Count > 0) return path;

            for (int i = 0; i < 4; i++)
            {
                foreach (int j in new[] { (i + 1) % 4, (i + 3) % 4 })
                {
                    Vector3 c1 = corners[i], c2 = corners[j];
                    if (!Clear(from, c1, k) || !Clear(c2, to, k)) continue;
                    float d = Vector3.Distance(from, c1) + Vector3.Distance(c1, c2) + Vector3.Distance(c2, to);
                    if (d < best) { best = d; path.Clear(); path.Add(c1); path.Add(c2); path.Add(to); }
                }
            }
            if (path.Count == 0) path.Add(to);
            return path;
        }

        static bool Clear(Vector3 a, Vector3 b, Rect k)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.2f));
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / n);
                if (p.x > k.xMin && p.x < k.xMax && p.z > k.yMin && p.z < k.yMax) return false;
            }
            return true;
        }
    }
}
