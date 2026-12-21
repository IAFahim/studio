using UnityEngine;

namespace Studio.AnimationLab
{
    public enum StagePage { Crowd, Motion, Targets, Shape }
    public enum StageView { Overview, FrontRow, CloseUp }

    public static class StageCamera
    {
        public static Rect Space(Vector2 size, Rect panel, Rect safe)
        {
            if (size.x < size.y) safe.yMin = Mathf.Max(safe.yMin, size.y - panel.yMin);
            else safe.xMin = Mathf.Max(safe.xMin, panel.xMax);
            return new Rect(safe.x / size.x, safe.y / size.y, safe.width / size.x, safe.height / size.y);
        }

        public static void Frame(Camera camera, AnimationStageSettings settings, Rect space,
            StagePage page, StageView view, int count, bool feet, bool side)
        {
            camera.rect = new Rect(0, 0, 1, 1);
            camera.ResetAspect();
            camera.fieldOfView = settings.Lens;
            float height = settings.ActorHeight;
            var center = Vector3.up * height * .51f;
            var half = new Vector3(.8f, height * .56f, .4f);
            float angle = settings.CloseAngle;
            float yaw = 180;
            float minimum = 0;
            if (page == StagePage.Crowd && view == StageView.Overview)
            {
                int columns = CrowdView.Columns(count, camera.aspect);
                float width = (columns - 1) * settings.Spacing;
                float depth = ((count - 1) / columns + 2) * settings.Spacing;
                center.z = -depth * .5f;
                half.x = width * .5f + 1;
                half.z = depth * .5f + 1;
                angle = settings.OverviewAngle;
            }
            else if (page == StagePage.Crowd && view == StageView.FrontRow)
            {
                angle = settings.OverviewAngle * .72f;
                half.x = 2.5f * settings.Spacing;
                half.z = 2f * settings.Spacing;
                center.z = -half.z;
            }
            else if (page == StagePage.Crowd) minimum = settings.CloseDistance;
            else if (page == StagePage.Shape)
            {
                yaw += side ? 79 : 18;
                center.y *= 1.1f;
                half.y *= 1.12f;
            }
            else if (page == StagePage.Motion)
            {
                yaw += 20;
                half.x = 1.0f;
            }
            else if (page == StagePage.Targets && feet)
            {
                center = new Vector3(.03f, .26f, .02f);
                half = new Vector3(.39f, .28f, .29f);
                yaw += 26;
                angle = 14;
            }
            else if (page == StagePage.Targets) yaw += 24;

            var rotation = Quaternion.Euler(angle, yaw, 0);
            float distance = Mathf.Max(minimum, Fit(camera, rotation, half, space));
            camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * distance, rotation);
            camera.nearClipPlane = Mathf.Max(.03f, distance * .01f);
            camera.farClipPlane = Mathf.Max(80, distance + half.magnitude + 50f);
            camera.ResetProjectionMatrix();
            var projection = camera.projectionMatrix;
            projection.m02 = 1 - space.center.x * 2;
            projection.m12 = 1 - space.center.y * 2;
            camera.projectionMatrix = projection;
        }

        static float Fit(Camera camera, Quaternion rotation, Vector3 half, Rect space)
        {
            var inverse = Quaternion.Inverse(rotation);
            float tangent = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) * .94f;
            float vertical = tangent * Mathf.Max(space.height, .1f);
            float horizontal = tangent * camera.aspect * Mathf.Max(space.width, .1f);
            float distance = 0;
            for (int i = 0; i < 8; i++)
            {
                var point = inverse * new Vector3((i & 1) == 0 ? half.x : -half.x,
                    (i & 2) == 0 ? half.y : -half.y, (i & 4) == 0 ? half.z : -half.z);
                distance = Mathf.Max(distance, Mathf.Max(Mathf.Abs(point.x) / horizontal, Mathf.Abs(point.y) / vertical) - point.z);
            }
            return distance;
        }
    }
}
