using UnityEngine;
using VRRacing.OceanTunnel;

namespace VRRacing.Desktop
{
    // The routes have already merged here. Sampling world-space stations keeps
    // the encounter aligned with the bend in either lane, without moving the view.
    internal sealed class R145Lead
    {
        const float Size = 2890f;
        const float First = 7500f;
        const float Interval = 100f;

        // Pairs are distance along -X and world Z, sampled at 100 m intervals of
        // driver travel. The two extra knots provide the end derivatives. The
        // head enters from the right, crosses the windscreen, then turns back
        // over the glass as the player catches up. The root never swims backward.
        static readonly Vector2[] Course = {
            new Vector2(7950,-264), // 7400
            new Vector2(7990,-330),
            new Vector2(8028,-398),
            new Vector2(8062,-458),
            new Vector2(8108,-520),
            new Vector2(8162,-580),
            new Vector2(8215,-656),
            new Vector2(8278,-737),
            new Vector2(8354,-818),
            new Vector2(8422,-862),
            new Vector2(8468,-835),
            new Vector2(8502,-777),
            new Vector2(8533,-701),
            new Vector2(8564,-621),
            new Vector2(8605,-541),
            new Vector2(8654,-470)
        };

        OceanLeviathanEncounter actor;
        OceanCreaturePatrol patrol;
        Animator animator;
        AnimatorCullingMode savedCulling;
        AudioSource legacy;
        Transform root;
        Vector3 savedScale, savedPosition;
        Quaternion savedRotation, axis;
        bool savedController, savedPatrol, savedMotion, savedAudio;
        float savedSpeed;
        float clock, station, previous, stroke;
        bool tracking;

        public void Bind(OceanLeviathanEncounter hero)
        {
            if (actor && actor == hero) return;
            Clear();
            if (!hero) return;
            actor = hero;
            root = hero.transform;
            savedPosition = root.localPosition;
            savedRotation = root.localRotation;
            savedScale = root.localScale;
            axis = Quaternion.Euler(hero.modelForwardEulerOffset);
            savedController = hero.enabled;
            hero.enabled = false;
            patrol = hero.GetComponent<OceanCreaturePatrol>();
            if (patrol)
            {
                savedPatrol = patrol.enabled;
                patrol.enabled = false;
            }
            legacy = hero.encounterAudio;
            if (legacy)
            {
                savedAudio = legacy.enabled;
                legacy.Stop();
                legacy.enabled = false;
            }
            animator = hero.GetComponentInChildren<Animator>(true);
            if (animator)
            {
                savedCulling = animator.cullingMode;
                savedMotion = animator.applyRootMotion;
                savedSpeed = animator.speed;
                if (savedMotion) animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            root.localScale = Vector3.one * Size;
            Place(First);
        }

        static Vector2 Point(float s)
        {
            float v = Mathf.Clamp((s - First) / Interval, 0f, Course.Length - 3.0001f);
            int k = 1 + (int)v;
            float u = v - (k - 1);
            Vector2 a = Course[k - 1], b = Course[k], c = Course[k + 1], d = Course[k + 2];
            return b + .5f * u * ((c - a) + u * ((2f*a - 5f*b + 4f*c - d)
                 + u * (3f*(b - c) + d - a)));
        }

        void Place(float s)
        {
            Vector2 pos = Point(s);
            Vector2 forward = Point(s + 2f) - Point(s - 2f);
            if (forward.sqrMagnitude < .000001f) forward = Vector2.right;
            // The glass crest rises from -91 to -87.25 m along this passage.
            // At scale 2890 the animated body spans roughly -29..+27 m in Y.
            // Keep the long tail level and limit roll when crossing the crest.
            // Bank into open water before the close pass. The rise moves the
            // flank above the header of an open car without moving the camera.
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(8030,8235,s))*
                       (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(8360,8505,s)));
            float y = -51f + 16.5f*lift + .72f * Mathf.Sin(clock * .49f + s*.004f);
            float bank = 1.25f * Mathf.Sin((s - 8050f) * .009f) + .16f * Mathf.Sin(clock * .65f);
            // The head pitches into the ascent and settles at the crest.
            float pitch179=.052f*Mathf.Sin(Mathf.Clamp01((s-8030f)/205f)*Mathf.PI)
                -.046f*Mathf.Sin(Mathf.Clamp01((s-8360f)/145f)*Mathf.PI);
            Vector3 heading = new Vector3(-forward.x,forward.magnitude*pitch179,forward.y);
            Quaternion rot = Quaternion.LookRotation(heading,Vector3.up)
                           * Quaternion.AngleAxis(bank,Vector3.forward) * axis;
            root.SetPositionAndRotation(new Vector3(-pos.x,y,pos.y),rot);
        }

        public void Tick(Vector3 car, float dt)
        {
            if (!actor || !root) return;
            float x = -car.x;
            // OceanProximityCuller owns activation. Do not wake the hierarchy or
            // change its entries. On a seek, initialise directly at that station.
            if (!actor.gameObject.activeInHierarchy || x < 7430 || x > 8770)
            {
                tracking = false;
                return;
            }
            float step = Mathf.Clamp(dt,0f,.2f);
            bool seek = !tracking || Mathf.Abs(x - previous) > 145f || station - x > 200f;
            if (seek)
            {
                clock = 0;
                station = x;
                stroke = .66f;
                tracking = true;
            }
            else if (step > 0)
            {
                // Never integrate an entrance timer. A driver braking for the
                // bend gets the same pass as one taking it at full speed.
                float speed = Mathf.Clamp((x - previous) / step,0,95);
                float next = Mathf.Max(x,station);
                // A finite glide on lift-off, followed by idle tail strokes.
                float spare = Mathf.Clamp01(1f - (next - x) / 18f);
                station = next + spare * Mathf.Max(0,3.8f - speed) * step;
                stroke = Mathf.Lerp(stroke,Mathf.Clamp(.24f + speed*.0105f,.24f,.94f),
                                    1f - Mathf.Exp(-2.2f * step));
                clock += step;
            }
            previous = x;
            if (animator) animator.speed = stroke;
            Place(station);
        }

        public void Clear()
        {
            tracking = false;
            clock = 0;
            if (root)
            {
                root.localScale = savedScale;
                root.localPosition = savedPosition;
                root.localRotation = savedRotation;
            }
            if (animator)
            {
                animator.speed = savedSpeed;
                animator.cullingMode = savedCulling;
                if (animator.applyRootMotion != savedMotion) animator.applyRootMotion = savedMotion;
            }
            if (legacy) legacy.enabled = savedAudio;
            if (patrol) patrol.enabled = savedPatrol;
            if (actor) actor.enabled = savedController;
            actor = null;
            root = null;
            patrol = null;
            legacy = null;
            animator = null;
        }
    }
}
