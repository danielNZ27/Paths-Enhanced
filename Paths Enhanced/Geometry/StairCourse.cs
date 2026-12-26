using Colossal.Mathematics;
using Game.Tools;
using Unity.Entities;
using Unity.Mathematics;

namespace Automatic_Stairs
{
    // A tool stroke can become several definitions before any network nodes exist.
    internal static class StairCourse
    {
        internal static bool Eligible(NetCourse course)
        {
            const CoursePosFlags skip = CoursePosFlags.IsGrid | CoursePosFlags.IsFixed | CoursePosFlags.DontCreate;
            return course.m_FixedIndex < 0 &&
                ((course.m_StartPosition.m_Flags | course.m_EndPosition.m_Flags) & skip) == 0 &&
                course.m_StartPosition.m_CourseDelta == 0 && course.m_EndPosition.m_CourseDelta == 1 &&
                math.distancesq(course.m_Curve.a.xz, course.m_Curve.d.xz) > 0.0001f;
        }

        internal static bool Follows(int seed, CoursePos end, int nextSeed, CoursePos start)
        {
            // CourseSplitSystem increments the seed for each piece of one stroke.
            // Never collapse a snap, a fixed point, or the boundary between clicks.
            const CoursePosFlags mask = CoursePosFlags.IsFirst | CoursePosFlags.IsLast |
                CoursePosFlags.IsFixed | CoursePosFlags.FreeHeight | CoursePosFlags.DisableMerge;
            return nextSeed == unchecked(seed + 1) && end.m_Entity == Entity.Null && start.m_Entity == Entity.Null &&
                (end.m_Flags & mask) == CoursePosFlags.FreeHeight && (start.m_Flags & mask) == CoursePosFlags.FreeHeight &&
                math.distancesq(end.m_Position, start.m_Position) < 0.0001f;
        }

        internal static bool OnLine(Bezier4x3 curve, float2 origin, float2 direction)
        {
            var side = new float2(-direction.y, direction.x);
            return math.dot(curve.d.xz - curve.a.xz, direction) > 0 &&
                math.abs(math.dot(curve.a.xz - origin, side)) < 0.015f &&
                math.abs(math.dot(curve.b.xz - origin, side)) < 0.015f &&
                math.abs(math.dot(curve.c.xz - origin, side)) < 0.015f &&
                math.abs(math.dot(curve.d.xz - origin, side)) < 0.015f;
        }

        // The tool snaps against the 3 m prefab. A wider custom deck can use
        // up the entire last section of an edge when the tool splits it.
        // Only redirect a clicked endpoint, never an automatic intersection.
        internal static bool TryUseEnd(ref NetCourse course, bool start, StairStyle drawing,
            Bezier4x3 existing, StairStyle placed, bool atEnd, Entity node, float3 anchor, float2 elevation)
        {
            var snap = start ? course.m_StartPosition : course.m_EndPosition;
            var opposite = start ? course.m_EndPosition : course.m_StartPosition;
            const CoursePosFlags skip = CoursePosFlags.DisableMerge | CoursePosFlags.IsParallel |
                CoursePosFlags.IsFixed | CoursePosFlags.IsGrid | CoursePosFlags.DontCreate;
            if ((snap.m_Flags & (CoursePosFlags.IsFirst | CoursePosFlags.IsLast)) == 0 ||
                ((snap.m_Flags | opposite.m_Flags) & skip) != 0 || node == Entity.Null ||
                node == opposite.m_Entity || snap.m_Entity == opposite.m_Entity ||
                !(snap.m_SplitPosition > 0 && snap.m_SplitPosition < 1)) return false;

            var split = MathUtils.Position(existing, snap.m_SplitPosition);
            var toward = math.normalizesafe(MathUtils.Tangent(existing, snap.m_SplitPosition).xz) * (atEnd ? 1 : -1);
            var curve = course.m_Curve;
            var axis = math.normalizesafe(start ? curve.b.xz-curve.a.xz : curve.c.xz-curve.d.xz);
            if (!StairGeometry.SquareTurn(toward, axis)) return false;
            float left = math.dot(anchor.xz-split.xz, toward);
            float shift = atEnd ? placed.Shift : -placed.Shift;
            var stub = new StairGeometry.JunctionArm(toward, placed.Width, shift);
            var main = new StairGeometry.JunctionArm(-toward, placed.Width, -shift);
            var branch = new StairGeometry.JunctionArm(axis, drawing.Width, start ? drawing.Shift : -drawing.Shift,
                (start ? curve.a.xz : curve.d.xz) - split.xz);
            if (left < 0 || math.distance(anchor.xz,split.xz) > left + 0.1f ||
                !StairGeometry.TryTee(split.xz,stub,main,branch,out var tee) ||
                StairGeometry.FitsOpenEnd(left,tee.CornerPad)) return false;

            // Move the preview definition only. Taper the correction across
            // the stroke so straight courses stay straight and the far snap stays put.
            float3 delta = anchor - (start ? curve.a : curve.d);
            curve.b += delta * (start ? 2f/3 : 1f/3);
            curve.c += delta * (start ? 1f/3 : 2f/3);
            if (start) curve.a = anchor;
            else curve.d = anchor;
            var next = math.normalizesafe(start ? curve.b.xz-curve.a.xz : curve.c.xz-curve.d.xz);
            if (!StairGeometry.SquareTurn(toward,next) || math.dot(next,axis) <= 0 ||
                math.distance(curve.a.xz,curve.d.xz) <= placed.Width/2) return false;
            snap.m_Position = anchor;
            snap.m_Entity = node;
            snap.m_Elevation = elevation;
            snap.m_SplitPosition = 0;
            if (start) course.m_StartPosition = snap;
            else course.m_EndPosition = snap;
            course.m_Curve = curve;
            course.m_StartPosition.m_Rotation = Game.Net.NetUtils.GetNodeRotation(curve.b - curve.a);
            course.m_EndPosition.m_Rotation = Game.Net.NetUtils.GetNodeRotation(curve.d - curve.c);
            course.m_Length = MathUtils.Length(curve);
            return true;
        }

        internal static NetCourse Span(NetCourse first, NetCourse last)
        {
            first.m_EndPosition = last.m_EndPosition;
            float3 a = first.m_Curve.a, d = last.m_Curve.d;
            first.m_Curve = new Bezier4x3(a, math.lerp(a, d, 1f / 3f), math.lerp(a, d, 2f / 3f), d);
            first.m_Length = math.distance(a, d);
            return first;
        }

        internal static void SetGrade(ref NetCourse course, float startY, float endY)
        {
            course.m_StartPosition.m_Position.y = course.m_Curve.a.y = startY;
            course.m_EndPosition.m_Position.y = course.m_Curve.d.y = endY;
            course.m_Curve.b.y = math.lerp(startY, endY, 1f / 3f);
            course.m_Curve.c.y = math.lerp(startY, endY, 2f / 3f);
            course.m_Length = MathUtils.Length(course.m_Curve);
        }
    }
}
