using System;
using System.Collections.Generic;

namespace OniTouchControls
{
    public sealed class TouchGestureRecognizer
    {
        private enum State { Idle, Candidate, Dragging, LongPress, Pair, WaitForRelease }

        private readonly TouchSettings settings;
        private readonly ITouchActions actions;
        private readonly Dictionary<int, TouchPoint> contacts = new Dictionary<int, TouchPoint>();
        private State state;
        private TouchRoute route;
        private int first;
        private int second;
        private TouchPoint start;
        private double startTime;
        private TouchPoint pairStartA;
        private TouchPoint pairStartB;
        private TouchPoint lastCenter;
        private float lastDistance;
        private double pairStartTime;
        private bool pairMoved;
        private bool pairTapPending;
        private bool pairTransforming;
        private bool pendingTap;
        private bool alternateCandidate;
        private TouchPoint pendingPoint;
        private double pendingUntil;
        private double pendingTapSeconds;
        internal Action<TouchRoute, string> TraceGesture { get; set; }
        internal double LastTapSeconds { get; private set; }

        public TouchGestureRecognizer(TouchSettings settings, ITouchActions actions)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (actions == null) throw new ArgumentNullException("actions");
            this.settings = settings;
            this.actions = actions;
        }

        public void Feed(TouchContact contact)
        {
            if (contact.Phase == ContactPhase.CancelAll)
            {
                Reset();
                return;
            }
            if (!settings.Enabled) return;

            switch (contact.Phase)
            {
                case ContactPhase.Down: OnDown(contact); break;
                case ContactPhase.Move: OnMove(contact); break;
                case ContactPhase.Up: OnUp(contact); break;
                case ContactPhase.Cancel:
                    if (contacts.Remove(contact.Id))
                    {
                        ReportGesture(route, "Cancel");
                        AbortUntilReleased();
                    }
                    break;
            }
        }

        public void Tick(double now)
        {
            if (!settings.Enabled)
            {
                Reset();
                return;
            }
            if (state == State.Pair) ApplyTransform();
            if (state == State.Idle && pendingTap && now >= pendingUntil) CommitPendingTap();
            if (state == State.Candidate && route == TouchRoute.Browse && now - startTime >= settings.LongPressSeconds)
            {
                var point = contacts[first];
                pendingTap = false;
                alternateCandidate = false;
                state = State.LongPress;
                ReportGesture(route, "LongPress");
                actions.LongPress(route, point);
            }
        }

        public void Reset()
        {
            contacts.Clear();
            AbortUntilReleased();
        }

        private void OnDown(TouchContact contact)
        {
            if (contacts.ContainsKey(contact.Id)) return;
            contacts.Add(contact.Id, contact.Point);
            if (state == State.WaitForRelease)
            {
                pairTapPending = false;
                return;
            }
            if (contacts.Count == 1)
            {
                BeginSingle(contact);
                return;
            }
            if (contacts.Count != 2 || state == State.LongPress)
            {
                AbortUntilReleased();
                return;
            }

            pendingTap = false;
            alternateCandidate = false;
            if (state == State.Dragging) actions.Cancel(route);
            if (!CanTransform(route) || !SameTransformSurface(route, actions.HitTest(contact.Point)))
            {
                state = State.WaitForRelease;
                return;
            }
            second = contact.Id;
            pairStartA = contacts[first];
            pairStartB = contact.Point;
            lastCenter = (pairStartA + pairStartB) * .5f;
            lastDistance = Distance(pairStartA, pairStartB);
            pairStartTime = contact.Seconds;
            pairMoved = false;
            pairTapPending = false;
            pairTransforming = false;
            state = State.Pair;
        }

        private void BeginSingle(TouchContact contact)
        {
            first = contact.Id;
            start = contact.Point;
            startTime = contact.Seconds;
            route = actions.HitTest(start);
            ReportGesture(route, "Down");
            if (route == TouchRoute.Ignore)
            {
                pendingTap = false;
                state = State.WaitForRelease;
                return;
            }
            alternateCandidate = settings.DoubleTapAlternate && pendingTap && route == TouchRoute.Browse &&
                contact.Seconds <= pendingUntil && WithinSlop(start, pendingPoint, 1.6f);
            if (pendingTap && !alternateCandidate) CommitPendingTap();

            // Tools display an aim/preview immediately. Only DragEnd can commit it.
            state = route == TouchRoute.Tool ? State.Dragging : State.Candidate;
            if (state == State.Dragging) actions.DragStart(route, start);
        }

        private void OnMove(TouchContact contact)
        {
            TouchPoint previous;
            if (!contacts.TryGetValue(contact.Id, out previous)) return;
            contacts[contact.Id] = contact.Point;
            if (state == State.Pair)
            {
                var origin = contact.Id == first ? pairStartA : pairStartB;
                if (!WithinSlop(contact.Point, origin, 1f)) pairMoved = true;
                return;
            }
            if (state == State.WaitForRelease)
            {
                if (pairTapPending && !WithinSlop(contact.Point, contact.Id == first ? pairStartA : pairStartB, 1f))
                    pairTapPending = false;
                return;
            }
            if (state == State.Candidate && !WithinSlop(start, contact.Point, 1f))
            {
                pendingTap = false;
                alternateCandidate = false;
                state = State.Dragging;
                actions.DragStart(route, start);
                previous = start;
            }
            if (state == State.Dragging && (contact.Point - previous).LengthSquared > 0f)
                actions.DragMove(route, previous, contact.Point);
        }

        private void OnUp(TouchContact contact)
        {
            if (!contacts.ContainsKey(contact.Id)) return;
            OnMove(contact);
            if (state == State.Pair)
            {
                ApplyTransform();
                if (pairTransforming) actions.EndTransform(route);
                pairTransforming = false;
                pairTapPending = settings.TwoFingerTapCancel && !pairMoved && contact.Seconds - pairStartTime <= .28;
                state = State.WaitForRelease;
            }
            contacts.Remove(contact.Id);
            if (contacts.Count != 0) return;

            var finished = state;
            state = State.Idle;
            if (finished == State.Dragging)
            {
                ReportGesture(route, "DragEnd");
                actions.DragEnd(route, contact.Point);
            }
            else if (finished == State.Candidate)
                FinishTap(contact);
            else if (finished == State.WaitForRelease && pairTapPending && contact.Seconds - pairStartTime <= .28)
            {
                ReportGesture(route, "AlternateTap");
                actions.AlternateTap(route, lastCenter);
            }
            else if (TraceGesture != null)
                TraceGesture(route, finished.ToString());
            pairTapPending = false;
            route = TouchRoute.Ignore;
        }

        private void FinishTap(TouchContact contact)
        {
            if (route == TouchRoute.Browse && contact.Seconds - startTime >= settings.LongPressSeconds)
            {
                pendingTap = false;
                ReportGesture(route, "LongPress");
                actions.LongPress(route, contact.Point);
            }
            else if (alternateCandidate && pendingTap && contact.Seconds - startTime <= .26)
            {
                pendingTap = false;
                ReportGesture(route, "AlternateTap");
                actions.AlternateTap(route, contact.Point);
            }
            else if (route == TouchRoute.Browse && settings.DoubleTapAlternate)
            {
                ReportGesture(route, "TapPending");
                pendingTap = true;
                pendingPoint = contact.Point;
                pendingTapSeconds = contact.Seconds;
                pendingUntil = contact.Seconds + .26;
            }
            else
            {
                ReportGesture(route, "Tap");
                LastTapSeconds = contact.Seconds;
                actions.Tap(route, contact.Point);
            }
            alternateCandidate = false;
        }

        private void CommitPendingTap()
        {
            pendingTap = false;
            // Tap validates the current world surface. A fresh HitTest would replace a UI press already captured for the next contact.
            ReportGesture(TouchRoute.Browse, "DelayedTap");
            LastTapSeconds = pendingTapSeconds;
            actions.Tap(TouchRoute.Browse, pendingPoint);
        }

        private void ApplyTransform()
        {
            var a = contacts[first];
            var b = contacts[second];
            var center = (a + b) * .5f;
            var distance = Distance(a, b);
            if (!pairMoved) return;
            if ((center - lastCenter).LengthSquared < .01f && Math.Abs(distance - lastDistance) < .1f) return;

            var ratio = distance < 3f || lastDistance < 3f ? 1f : distance / lastDistance;
            var scale = (float)Math.Pow(Math.Max(.2f, Math.Min(5f, ratio)), settings.ZoomSensitivity);
            pairTransforming = true;
            actions.Transform(route, lastCenter, center, scale);
            lastCenter = center;
            lastDistance = distance;
        }

        private void AbortUntilReleased()
        {
            var previous = state;
            state = contacts.Count == 0 ? State.Idle : State.WaitForRelease;
            pendingTap = false;
            alternateCandidate = false;
            pairTapPending = false;
            if (pairTransforming) actions.EndTransform(route);
            pairTransforming = false;
            if (previous == State.Dragging || previous == State.Candidate || previous == State.Pair)
                actions.Cancel(route);
            route = TouchRoute.Ignore;
        }

        private void ReportGesture(TouchRoute value, string action)
        {
            var trace = TraceGesture;
            if (trace != null)
                trace(value, action);
        }

        private bool WithinSlop(TouchPoint a, TouchPoint b, float factor)
        {
            var slop = Math.Max(1f, settings.DragThreshold) * factor;
            return (a - b).LengthSquared <= slop * slop;
        }

        private static bool CanTransform(TouchRoute value)
        {
            return value == TouchRoute.Browse || value == TouchRoute.Tool || value == TouchRoute.Research || value == TouchRoute.StarMap;
        }

        private static bool SameTransformSurface(TouchRoute a, TouchRoute b)
        {
            return a == b || ((a == TouchRoute.Tool || a == TouchRoute.Browse) &&
                (b == TouchRoute.Tool || b == TouchRoute.Browse));
        }

        private static float Distance(TouchPoint a, TouchPoint b)
        {
            return (float)Math.Sqrt((a - b).LengthSquared);
        }
    }
}
