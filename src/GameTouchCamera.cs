using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace OniTouchControls
{
    public sealed partial class GameTouchActions
    {
        private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo CameraZoomTarget = typeof(CameraController).GetField("<targetOrthographicSize>k__BackingField", InstanceFields);
        private static readonly FieldInfo CameraZoomMax = typeof(CameraController).GetField("maxOrthographicSize", InstanceFields);
        private static readonly FieldInfo MenuResearch = typeof(ManagementMenu).GetField("researchScreen", InstanceFields);
        private static readonly FieldInfo ResearchMin = typeof(ResearchScreen).GetField("minZoom", InstanceFields);
        private static readonly FieldInfo ResearchMax = typeof(ResearchScreen).GetField("maxZoom", InstanceFields);
        private static readonly FieldInfo ResearchTarget = typeof(ResearchScreen).GetField("targetZoom", InstanceFields);
        private static readonly FieldInfo ResearchCurrent = typeof(ResearchScreen).GetField("currentZoom", InstanceFields);
        private static readonly FieldInfo ResearchCenter = typeof(ResearchScreen).GetField("zoomCenterLock", InstanceFields);
        private static readonly FieldInfo ResearchAutoZoom = typeof(ResearchScreen).GetField("zoomingToTarget", InstanceFields);
        private static readonly FieldInfo ResearchInertia = typeof(ResearchScreen).GetField("dragInteria", InstanceFields);
        private static readonly FieldInfo ClusterScroll = typeof(ClusterMapScreen).GetField("mapScrollRect", InstanceFields);
        private static readonly FieldInfo ClusterTarget = typeof(ClusterMapScreen).GetField("m_targetZoomScale", InstanceFields);
        private static readonly FieldInfo ClusterCurrent = typeof(ClusterMapScreen).GetField("m_currentZoomScale", InstanceFields);
        private static readonly FieldInfo ClusterAutoFocus = typeof(ClusterMapScreen).GetField("movingToTargetNISPosition", InstanceFields);

        public void Transform(TouchRoute route, TouchPoint previousCenter, TouchPoint center, float scale)
        {
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f)
                return;
            if (route == TouchRoute.Browse || route == TouchRoute.Tool)
                MoveWorld(previousCenter, center, scale);
            else if (route == TouchRoute.Research)
                MoveResearch(previousCenter, center, scale);
            else if (route == TouchRoute.StarMap)
                MoveStarMap(previousCenter, center, scale);
        }

        public void EndTransform(TouchRoute route)
        {
            if (route == TouchRoute.StarMap)
            {
                var scroll = CurrentClusterScroll();
                if (scroll != null) scroll.StopMovement();
                else
                {
                    var vanilla = CurrentLegacyStarmap();
                    var vanillaScroll = vanilla == null || vanilla.Map == null ? null : LegacyScroll(vanilla.Map);
                    if (vanillaScroll != null) vanillaScroll.StopMovement();
                }
            }
        }

        private static void MoveWorld(TouchPoint previousCenter, TouchPoint center, float scale)
        {
            var cameraController = CameraController.Instance;
            if (cameraController == null || cameraController.DisableUserCameraControl ||
                CurrentModal() != null || CurrentResearch() != null || CurrentClusterMap() != null || CurrentLegacyStarmap() != null)
                return;
            var camera = cameraController.baseCamera != null ? cameraController.baseCamera : Camera.main;
            if (camera == null || !camera.orthographic)
                return;

            var previousWorld = ScreenPoint(camera, previousCenter);
            float previousSize = cameraController.OrthographicSize;
            if (CameraZoomTarget != null && previousSize > 0f)
            {
                float minimum = Mathf.Max(0.01f, cameraController.minOrthographicSize);
                float maximum = Mathf.Max(minimum, ReadNumber(CameraZoomMax, cameraController, CameraController.DEFAULT_MAX_ORTHO_SIZE));
                float target = Mathf.Clamp(previousSize / scale, minimum, maximum);
                if (!Mathf.Approximately(previousSize, target))
                {
                    cameraController.OrthographicSize = target;
                    CameraZoomTarget.SetValue(cameraController, target);
                }
            }
            var currentWorld = ScreenPoint(camera, center);
            var position = cameraController.transform.position;
            position.x += previousWorld.x - currentWorld.x;
            position.y += previousWorld.y - currentWorld.y;
            cameraController.ClearFollowTarget();
            cameraController.isTargetPosSet = false;
            cameraController.SetPosition(position);
        }

        private static Vector3 ScreenPoint(Camera camera, TouchPoint point)
        {
            return camera.ScreenToWorldPoint(new Vector3(point.X, point.Y, -camera.transform.position.z));
        }

        private static ResearchScreen CurrentResearch()
        {
            var menu = ManagementMenu.Instance;
            var research = menu == null || MenuResearch == null ? null : MenuResearch.GetValue(menu) as ResearchScreen;
            return research != null && research.isActiveAndEnabled && research.IsScreenActive() ? research : null;
        }

        private static RectTransform CurrentResearchContent()
        {
            var research = CurrentResearch();
            return research == null || research.scrollContent == null
                ? null : research.scrollContent.GetComponent<RectTransform>();
        }

        private static ClusterMapScreen CurrentClusterMap()
        {
            var map = ClusterMapScreen.Instance;
            return map != null && map.isActiveAndEnabled && map.IsScreenActive() ? map : null;
        }

        private static KScrollRect CurrentClusterScroll()
        {
            var map = CurrentClusterMap();
            return map == null || ClusterScroll == null ? null : ClusterScroll.GetValue(map) as KScrollRect;
        }

        private static StarmapScreen CurrentLegacyStarmap()
        {
            var map = StarmapScreen.Instance;
            return map != null && map.isActiveAndEnabled && map.IsScreenActive() ? map : null;
        }

        private static void MoveResearch(TouchPoint previousCenter, TouchPoint center, float scale)
        {
            var research = CurrentResearch();
            var content = CurrentResearchContent();
            var modal = CurrentModal();
            if (research == null || content == null || (modal != null && modal != research))
                return;
            float target = content.localScale.x;
            if (ResearchCurrent != null && ResearchTarget != null)
                target = Mathf.Clamp(target * scale, ReadNumber(ResearchMin, research, 0.1f), ReadNumber(ResearchMax, research, 2f));
            MoveContent(content, previousCenter, center, target);
            if (ResearchCurrent != null && ResearchTarget != null)
            {
                ResearchCurrent.SetValue(research, target);
                ResearchTarget.SetValue(research, target);
            }
            if (ResearchCenter != null) ResearchCenter.SetValue(research, false);
            if (ResearchAutoZoom != null) ResearchAutoZoom.SetValue(research, false);
            if (ResearchInertia != null) ResearchInertia.SetValue(research, Vector2.zero);
        }

        private static void MoveStarMap(TouchPoint previousCenter, TouchPoint center, float scale)
        {
            var legacyMap = CurrentLegacyStarmap();
            var modal = CurrentModal();
            if (legacyMap != null && (modal == null || modal == legacyMap))
            {
                MoveLegacyStarmap(legacyMap, previousCenter, center, scale);
                return;
            }
            var map = CurrentClusterMap();
            var scroll = CurrentClusterScroll();
            if (modal != null || map == null || scroll == null || scroll.content == null)
                return;
            var content = scroll.content;
            float target = content.localScale.x;
            if (ClusterCurrent != null && ClusterTarget != null)
                target = Mathf.Clamp(target * scale, 50f, 150f);
            scroll.StopMovement();
            MoveContent(content, previousCenter, center, target);
            if (ClusterCurrent != null && ClusterTarget != null)
            {
                ClusterCurrent.SetValue(map, target);
                ClusterTarget.SetValue(map, target);
            }
            if (ClusterAutoFocus != null) ClusterAutoFocus.SetValue(map, false);
        }

        private static ScrollRect LegacyScroll(RectTransform map)
        {
            var scroll = map.GetComponent<ScrollRect>();
            return scroll != null ? scroll : map.GetComponentInChildren<ScrollRect>();
        }

        private static void MoveLegacyStarmap(StarmapScreen map, TouchPoint previousCenter, TouchPoint center, float scale)
        {
            var viewport = map.Map;
            if (viewport == null)
                return;
            var scroll = LegacyScroll(viewport);
            var list = scroll == null ? viewport.GetComponentInChildren<VerticalLayoutGroup>() : null;
            var content = scroll != null ? scroll.content : list == null ? null : list.GetComponent<RectTransform>();
            if (content == null || content == viewport)
                return;

            if (scroll != null) scroll.StopMovement();
            float target = Mathf.Clamp(content.localScale.x * scale, 0.65f, 2.25f);
            MoveContent(content, previousCenter, center, target);
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, content);
            var frame = viewport.rect;
            float offsetX = LimitedOffset(bounds.min.x, bounds.max.x, frame.xMin, frame.xMax);
            float offsetY = LimitedOffset(bounds.min.y, bounds.max.y, frame.yMin, frame.yMax);
            content.position += viewport.TransformVector(new Vector3(offsetX, offsetY, 0f));
        }

        private static float LimitedOffset(float contentMin, float contentMax, float frameMin, float frameMax)
        {
            if (contentMax - contentMin < frameMax - frameMin)
                return (frameMin + frameMax - contentMin - contentMax) * 0.5f;
            if (contentMin > frameMin) return frameMin - contentMin;
            if (contentMax < frameMax) return frameMax - contentMax;
            return 0f;
        }

        private static void MoveContent(RectTransform content, TouchPoint previousCenter, TouchPoint center, float scale)
        {
            var canvas = content.GetComponentInParent<Canvas>();
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 previousLocal;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(content, ToVector(previousCenter), camera, out previousLocal))
                return;

            var localScale = content.localScale;
            if (scale > 0f && !Mathf.Approximately(localScale.x, scale))
                content.localScale = new Vector3(scale, scale, localScale.z);

            Vector2 currentLocal;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(content, ToVector(center), camera, out currentLocal))
            {
                Vector2 difference = currentLocal - previousLocal;
                content.position += content.TransformVector(new Vector3(difference.x, difference.y, 0f));
            }
        }

        private static float ReadNumber(FieldInfo field, object instance, float fallback)
        {
            if (field == null || field.FieldType != typeof(float))
                return fallback;
            float result = (float)field.GetValue(instance);
            return float.IsNaN(result) || float.IsInfinity(result) || result <= 0f ? fallback : result;
        }
    }
}
