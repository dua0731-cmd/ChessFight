using UnityEngine;

namespace ChessFight.Game
{
    // R1135, 크게 보기 (the user 2026-12-23: "더블 클릭하면 각 칼 탈 것 등등 그 페이지마나 보일 수있게 할거야 기본으로360도 돌아가고 마우스로 회전 할 수 있게"):
    // a thing of 꾸미기 alone in the middle. It turns round and round by itself; a drag turns and tips it, a flick keeps it going for a
    // moment, and let go it goes on by itself again; the wheel comes nearer to what is under the pointer - the camera's picture
    // enlarged there, so nothing bends and it stays sharp - and the right button moves that about. The stand glides there from the
    // page and back.
    public sealed partial class LobbyStage
    {
        const float LookTurn = 27f, LookPause = 1.5f;   // degrees a second by itself; how long it stays as it was left
        const float LookTip = 62f, LookUnder = 12f, LookNearest = 4f, SlideTime = .42f;
        const float LookStart = -34f;

        bool lookNear, lookHeld, lookStill;
        float nearYaw, lookPitch, lookSpin, lookRest = 9f, lookWay = 1f, lookDragged;
        float lookZoom = 1f, lookZoomTo = 1f, standSlide = 1f, standDiscTo = 1f;
        Vector2 lookPan, lookPanTo;   // where the enlarged picture is moved to: its middle, -1 to 1 the base picture's edges
        bool lookCropped;
        Vector3 standFrom, standWas;

        /// <summary>Held still where it is, not turning by itself.</summary>
        public bool GoodStill
        {
            get => lookStill;
            set { lookStill = value; lookRest = 9f; }
        }

        /// <summary>How near it is looked at: 1 is all of it.</summary>
        public float GoodZoom => lookZoomTo;

        // On the page or near; `anew`: something else stands there now.
        void LookFrom(bool near, bool anew)
        {
            if (near != lookNear)
            {
                // from where it is seen now; what stays the same thing keeps the way it is turned
                standFrom = standWas;
                standSlide = standAt == null || GameSettings.ReduceShake ? 1f : 0f;
                if (near) nearYaw = Mathf.DeltaAngle(0f, showcaseYaw * Mathf.Rad2Deg);
                else showcaseYaw = Mathf.DeltaAngle(0f, nearYaw) * Mathf.Deg2Rad;
                lookStill = false;
            }
            if (near && anew) nearYaw = LookStart;
            if (near != lookNear || anew)
            {
                lookZoom = lookZoomTo = 1f;
                lookPan = lookPanTo = Vector2.zero;
                lookPitch = lookSpin = lookDragged = 0f;
                lookRest = 9f;
                lookWay = 1f;
                lookHeld = false;
            }
            lookNear = near;
        }

        /// <summary>The pointer takes hold of it or lets go.</summary>
        public void HoldGood(bool held)
        {
            if (lookHeld && !held && Mathf.Abs(lookSpin) > 40f) lookWay = Mathf.Sign(lookSpin);
            lookHeld = held;
            lookDragged = 0f;
            lookRest = 0f;
            if (held) lookSpin = 0f;
        }

        /// <summary>A drag, in the page's pixels: its front goes with the pointer, round and up and down.</summary>
        public void DragGood(Vector2 by)
        {
            float turn = -by.x * .5f / Mathf.Sqrt(lookZoomTo);
            nearYaw += turn;
            lookDragged += turn;
            lookPitch = Mathf.Clamp(lookPitch + by.y * .4f / Mathf.Sqrt(lookZoomTo), -LookUnder, LookTip);
        }

        /// <summary>The wheel: nearer to what is under the pointer (a place on the screen, 0 to 1 from the bottom left).</summary>
        public void ZoomGood(float notches, Vector2 pointer)
        {
            if (!lookNear) return;
            float before = lookZoomTo;
            lookZoomTo = Mathf.Clamp(lookZoomTo * Mathf.Pow(1.2f, notches), 1f, LookNearest);
            lookRest = Mathf.Min(lookRest, 0f);   // still for a moment
            var at = pointer * 2f - Vector2.one;
            lookPanTo = at - (at - lookPanTo) * (lookZoomTo / before);
            PanGood(Vector2.zero);
        }

        /// <summary>The enlarged picture moved, in shares of the screen; never past the edge of the whole one.</summary>
        public void PanGood(Vector2 by)
        {
            lookPanTo += by * 2f;
            float room = lookZoomTo - 1f;
            lookPanTo = new Vector2(Mathf.Clamp(lookPanTo.x, -room, room), Mathf.Clamp(lookPanTo.y, -room, room));
        }

        // The camera's own picture for placing things by it, then the part of it that is looked at.
        void Uncrop()
        {
            if (!lookCropped) return;
            lookCropped = false;
            view.ResetProjectionMatrix();
        }

        void Crop()
        {
            if (!lookNear || lookZoom < 1.002f) return;
            var part = Matrix4x4.identity;
            part.m00 = part.m11 = lookZoom;
            part.m03 = lookPan.x;
            part.m13 = lookPan.y;
            view.projectionMatrix = part * view.projectionMatrix;
            lookCropped = true;
        }

        /// <summary>All of it again, upright.</summary>
        public void RestGood()
        {
            lookZoomTo = 1f;
            lookPanTo = Vector2.zero;
            lookRest = 9f;
        }

        void TickLook(float dt)
        {
            dt = Mathf.Min(dt, .05f);   // a long frame while something is loaded does not turn it past its front
            standDisc = Mathf.Lerp(standDisc, standDiscTo, 1f - Mathf.Exp(-dt * 12f));
            if (!lookNear) return;
            float soft = 1f - Mathf.Exp(-dt * 13f);
            lookZoom = Mathf.Lerp(lookZoom, lookZoomTo, soft);
            lookPan = Vector2.Lerp(lookPan, lookPanTo, soft);
            if (lookHeld)
            {
                lookSpin = Mathf.Lerp(lookSpin, lookDragged / Mathf.Max(.001f, dt), 1f - Mathf.Exp(-dt * 16f));
                lookDragged = 0f;
                lookRest = 0f;
                return;
            }
            lookRest += dt;
            bool own = lookRest > LookPause;
            lookSpin = Mathf.Lerp(lookSpin, own && !lookStill ? LookTurn * lookWay / lookZoomTo : 0f, 1f - Mathf.Exp(-dt * (own ? 2.4f : 3.2f)));
            nearYaw = Mathf.Repeat(nearYaw + lookSpin * dt, 360f);
            if (own && !lookStill) lookPitch = Mathf.Lerp(lookPitch, 0f, 1f - Mathf.Exp(-dt * 1.1f));
        }

        // Where the page wants the stand now, or on its way there.
        Vector3 StandNow()
        {
            var at = standAt();
            if (standSlide < 1f)
            {
                standSlide = Mathf.Min(1f, standSlide + Time.unscaledDeltaTime / SlideTime);
                at = Vector3.Lerp(standFrom, at, Smooth(standSlide));
            }
            standWas = at;
            return at;
        }

        // All of it tipped towards the camera or away, about its middle.
        void TipAll(Vector3 foot)
        {
            if (Mathf.Abs(lookPitch) < .05f) return;
            var about = foot + Vector3.up * (goodMiddle * standSize);
            var tip = Quaternion.AngleAxis(-lookPitch, view.transform.right);
            Tip(standBody.transform);
            Tip(good?.Root);
            if (ownSword != null) Tip(ownSword.transform);
            if (goodSlab != null) Tip(goodSlab.transform);
            if (showcase != null) Tip(showcase.Root.transform);

            void Tip(Transform part)
            {
                if (part != null) part.SetPositionAndRotation(about + tip * (part.position - about), tip * part.rotation);
            }
        }
    }
}
