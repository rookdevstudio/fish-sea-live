using System.Collections;
using UnityEngine;

namespace FishSeaLive
{
    public class KingfisherAgent : MonoBehaviour
    {
        private FishSeaGame game;
        private Transform modelHolder, leftWing, rightWing;
        private Quaternion leftRest, rightRest;
        private float offset, speed, direction, nextScan, nextIdleHunt;
        private bool scenic;
        private float patrolPhase, clock, flapPhase, bank;
        private float flapRate = 1f, wingEffort = 1f;
        private Vector3 previousPosition, flightHeading;
        private Animator flightAnimator;
        private AnimationState flightClip;
        private FishAgent prey;
        private Coroutine dive;
        public bool IsHunting => dive != null;

        public void Configure(FishSeaGame owner, GameObject art, RuntimeAnimatorController controller, int index)
        {
            game = owner;
            offset = index*.56f;
            direction = index%2 == 0 ? -1 : 1;
            speed = scenic ? 2.25f : 3.2f + index*.27f;
            SetPatrolPhase(scenic ? -8.7f : 9f-index*5.2f);
            previousPosition = transform.position = PatrolPosition();
            flightHeading = PatrolTangent().normalized;
            nextIdleHunt = Time.time + 2f + index*.52f;
            modelHolder = new GameObject("Kingfisher").transform;
            modelHolder.SetParent(transform,false);
            modelHolder.localRotation = ModelTools.MotionRotation(flightHeading);
            if (art == null)
            {
                ModelTools.CreateFallbackFish(modelHolder,new Color(.15f,.66f,.91f));
                return;
            }
            modelHolder.localRotation = Quaternion.identity;
            GameObject bird = Instantiate(art,modelHolder);
            Transform[] rig = bird.GetComponentsInChildren<Transform>(true);
            Transform head = ModelTools.FindPart(rig,"CK Head_");
            Transform rear = ModelTools.FindPart(rig,"CK TailNub_");
            if (controller != null)
            {
                flightAnimator = bird.GetComponentInChildren<Animator>();
                if (flightAnimator == null) flightAnimator = bird.AddComponent<Animator>();
                flightAnimator.runtimeAnimatorController = controller;
                flightAnimator.applyRootMotion = false;
                flightAnimator.Update(0f);
            }
            else
            {
                foreach (Animation animation in bird.GetComponentsInChildren<Animation>())
                {
                    foreach (AnimationState clip in animation)
                    {
                        if (!clip.name.Contains("fly1")) continue;
                        clip.wrapMode = WrapMode.Loop;
                        animation.Play(clip.name);
                        clip.normalizedTime = scenic ? .28f : Mathf.Repeat(index*.19f,1f);
                        animation.Sample();
                        flightClip = clip;
                        break;
                    }
                    if (flightClip != null) break;
                    animation.enabled = false;
                }
            }

            Vector3 nose = head != null && rear != null ? head.position-rear.position : Vector3.forward;
            ModelTools.Normalize(bird.transform,scenic ? 1.72f : 2.75f,nose);
            if (flightClip == null && flightAnimator == null)
            {
                float noseUp = Mathf.Atan2(nose.y,new Vector2(nose.x,nose.z).magnitude)*Mathf.Rad2Deg;
                bird.transform.localRotation = Quaternion.Euler(0,0,-noseUp)*bird.transform.localRotation;
                leftWing = ModelTools.FindPart(rig,"CK L Wing Cen ");
                rightWing = ModelTools.FindPart(rig,"CK R Wing Cen ");
                if (leftWing != null) leftRest = leftWing.localRotation;
                if (rightWing != null) rightRest = rightWing.localRotation;
            }
            modelHolder.localRotation = ModelTools.MotionRotation(flightHeading);
        }

        internal void ConfigureScenic(FishSeaGame owner)
        {
            scenic = true;
            Configure(owner, owner.kingfisherModel, owner.kingfisherAnimator, 0);
        }

        private float CruiseY => game.surfaceY + (scenic ? 3.25f : 2.04f + offset);
        private float Center => (game.leftEdge+game.rightEdge)*.5f;
        private float Radius => Mathf.Max(.5f,(game.rightEdge-game.leftEdge)*.5f-1.6f);
        private float DepthRadius => scenic ? 1.7f : 2.45f;

        private void SetPatrolPhase(float x)
        {
            patrolPhase = Mathf.Asin(Mathf.Clamp((x-Center)/Radius,-.985f,.985f));
            if (direction < 0f) patrolPhase = Mathf.PI-patrolPhase;
        }

        private Vector3 PatrolPosition() => new Vector3(Center + Radius*Mathf.Sin(patrolPhase),
            CruiseY + Mathf.Sin(patrolPhase*3f+offset)*.28f,
            (scenic ? 8.35f : -1.5f)-DepthRadius*Mathf.Cos(patrolPhase));

        private Vector3 PatrolTangent() => new Vector3(Radius*Mathf.Cos(patrolPhase),
            .84f*Mathf.Cos(patrolPhase*3f+offset), DepthRadius*Mathf.Sin(patrolPhase));

        private void Update()
        {
            if (game == null || Time.deltaTime <= 0) return;
            float dt = Time.deltaTime;
            clock += dt;
            if (!IsHunting)
            {
                patrolPhase = Mathf.Repeat(patrolPhase+dt*speed/Mathf.Max(5.6f,PatrolTangent().magnitude),2f*Mathf.PI);
                transform.position = PatrolPosition();
                direction = Mathf.Sign(Mathf.Cos(patrolPhase));
                float burst = .5f+.5f*Mathf.Sin(clock*2.6f+offset);
                wingEffort = Mathf.Lerp(.46f,1.12f,Mathf.SmoothStep(0,1,burst));
                if (!scenic && Time.time >= nextScan)
                {
                    nextScan = Time.time+.23f;
                    FishAgent target = game.GetReplacementTarget(transform.position);
                    if (target == null && Time.time >= nextIdleHunt)
                    {
                        target = game.GetIdleTarget();
                        nextIdleHunt = Time.time + 1.5f;
                    }
                    if (target != null) dive = StartCoroutine(Dive(target));
                }
            }

            flapRate = Mathf.Lerp(flapRate,wingEffort,1f-Mathf.Exp(-8f*dt));
            if (flightClip != null) flightClip.speed = flapRate;
            if (flightAnimator != null) flightAnimator.speed = flapRate;
            flapPhase = Mathf.Repeat(flapPhase+dt*28f*flapRate,2f*Mathf.PI);
            float flap = Mathf.Sin(flapPhase+offset)*(18f+flapRate*23f);
            if (leftWing != null) leftWing.localRotation = leftRest*Quaternion.Euler(0,0,flap);
            if (rightWing != null) rightWing.localRotation = rightRest*Quaternion.Euler(0,0,-flap);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (game == null || dt <= 0) return;
            Vector3 moved = transform.position-previousPosition;
            previousPosition = transform.position;
            if (moved.sqrMagnitude < .0000001f) return;
            Vector3 next = Vector3.RotateTowards(flightHeading,moved.normalized,dt*11f,0f);
            float turn = Vector3.Cross(flightHeading,next).y/dt;
            bank = Mathf.Lerp(bank,Mathf.Clamp(-turn*7.5f,-31f,31f),1f-Mathf.Exp(-7f*dt));
            flightHeading = next;
            modelHolder.localRotation = ModelTools.MotionRotation(flightHeading,bank);
        }

        private static Vector3 FlightCurve(Vector3 start, Vector3 guideA, Vector3 guideB, Vector3 end, float t)
        {
            float u = 1f-t;
            return u*u*u*start + 3f*u*u*t*guideA + 3f*u*t*t*guideB + t*t*t*end;
        }

        internal bool TryPreviewAttack(FishAgent fish)
        {
            if (IsHunting || fish == null || fish.IsBusy || fish.IsEliminated) return false;
            dive = StartCoroutine(Dive(fish,true));
            return true;
        }

        private bool CanContinueDive(FishAgent fish, bool preview)
        {
            return preview ? fish != null && !fish.IsEliminated : game.CanBirdCatch(fish);
        }

        private IEnumerator Dive(FishAgent fish, bool preview = false)
        {
            prey = fish;
            prey.ReserveForBird(true);
            Vector3 start = transform.position;
            Vector3 fishStart = fish.transform.position;
            direction = fishStart.x >= start.x ? 1f : -1f;
            Vector3 ahead = Vector3.right*direction;
            Vector3 fishAtSurface = new Vector3(fishStart.x+direction*.38f,game.MaxFishY(fish.SwimMargin)-.15f,fishStart.z);
            Vector3 above = new Vector3(fishAtSurface.x-direction*1.1f,game.surfaceY+1.45f,fishStart.z-.9f);
            float approach = Mathf.Clamp(Vector3.Distance(start,above)*.108f,.65f,1.85f);
            Vector3 approachGuide = start + flightHeading*Mathf.Min(1.55f,approach*1.25f) + Vector3.up*.18f;
            Vector3 diveGuide = above - ahead*.75f + Vector3.up*.52f;
            fish.TurnTo(fishAtSurface-fishStart);
            wingEffort = 1.33f;
            float elapsed = 0;
            while (elapsed < approach && CanContinueDive(prey,preview))
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed/approach);
                transform.position = FlightCurve(start,approachGuide,diveGuide,above,t);
                prey.MoveTo(Vector3.Lerp(fishStart,fishAtSurface,Mathf.SmoothStep(0,1,t)));
                yield return null;
            }

            if (CanContinueDive(prey,preview))
            {
                start = transform.position;
                Vector3 grab = fish.transform.position + new Vector3(-.28f*direction,.26f,-.45f);
                Vector3 diveStart = start + ahead*.30f - Vector3.up*.32f;
                Vector3 diveEnd = grab - ahead*.26f + Vector3.up*.65f;
                elapsed = 0;
                wingEffort = .30f;
                while (elapsed < .42f && CanContinueDive(prey,preview))
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Pow(Mathf.Clamp01(elapsed/.42f),1.2f);
                    transform.position = FlightCurve(start,diveStart,diveEnd,grab,t);
                    yield return null;
                }
                if (CanContinueDive(prey,preview))
                {
                    Vector3 waterline = new Vector3(grab.x,game.surfaceY,grab.z);
                    if (preview) game.DiveFeedback(waterline,prey.transform.position);
                    else game.BirdCaught(prey,waterline);
                }
            }
            ReleasePrey();

            wingEffort = 1.55f;
            start = transform.position;
            SetPatrolPhase(start.x+direction*2.7f);
            Vector3 flight = PatrolPosition();
            Vector3 climb = start + ahead*.37f + Vector3.up*(flight.y-start.y)*.72f;
            Vector3 level = flight-PatrolTangent().normalized*1.15f;
            elapsed = 0;
            while (elapsed < .89f)
            {
                elapsed += Time.deltaTime;
                transform.position = FlightCurve(start,climb,level,flight,Mathf.Clamp01(elapsed/.89f));
                yield return null;
            }
            nextScan = Time.time+.35f;
            nextIdleHunt = Time.time+3.1f;
            dive = null;
        }

        private void ReleasePrey()
        {
            if (prey != null && !prey.IsEliminated) prey.ReserveForBird(false);
            prey = null;
        }

        internal void CancelDive()
        {
            if (dive != null) StopCoroutine(dive);
            dive = null;
            ReleasePrey();
            if (game == null) return;
            SetPatrolPhase(transform.position.x);
            previousPosition = transform.position = PatrolPosition();
            flightHeading = PatrolTangent().normalized;
            wingEffort = flapRate = 1f;
            bank = 0f;
        }

        private void OnDestroy() => ReleasePrey();
    }
}
