using System.Collections.Generic;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Entities;
using Unity.Mathematics;

namespace Automatic_Stairs
{
    public partial class StairRenderSystem
    {
        private readonly List<Entity> m_JoiningEdges = new List<Entity>(8);
        private readonly List<StairGeometry.JunctionArm> m_Arms = new List<StairGeometry.JunctionArm>(8);

        private void ResolveJoins(Entity entity, bool preview, StairStyle style, bool grounded,
            out StairGeometry.Join start, out StairGeometry.Join end)
        {
            var ends = EntityManager.GetComponentData<Edge>(entity);
            start = Seam(entity, ends.m_Start, EntityManager.GetComponentData<StartNodeGeometry>(entity).m_Geometry,
                preview, style, grounded);
            end = Seam(entity, ends.m_End, EntityManager.GetComponentData<EndNodeGeometry>(entity).m_Geometry,
                preview, style, grounded);
        }

        // The validation pass precedes rendering. Use the same joins and
        // outline without generating detailed rails, steps or furniture.
        internal float3[] PreviewOutline(Entity entity, float surface)
        {
            var route = EntityManager.GetComponentData<Curve>(entity).m_Bezier;
            bool grounded = OnGround(route);
            var style = StyleFor(entity, true);
            ResolveJoins(entity, true, style, grounded, out var start, out var end);
            return StairGeometry.Build(route,style.Width,surface,start,end,rail:RailType.None,
                shift:style.Shift,distant:true,mode:style.Mode,grounded:grounded)?.ClipOutline;
        }

        private StairGeometry.Join Seam(Entity self, Entity vertex, EdgeNodeGeometry node, bool preview, StairStyle style, bool grounded)
        {
            if (!EntityManager.HasBuffer<ConnectedEdge>(vertex)) return default;

            // A permanent edge can be Hidden while the tool displays a replacement.
            // It still owns its side of the joint until the edit is committed.
            m_JoiningEdges.Clear();
            bool through = false;
            var other = default(EdgeNodeGeometry);
            foreach (var link in EntityManager.GetBuffer<ConnectedEdge>(vertex, true))
            {
                Entity edge = link.m_Edge;
                if (edge == self || !EntityManager.HasComponent<Edge>(edge) ||
                    EntityManager.HasComponent<Deleted>(edge)) continue;
                bool temp = EntityManager.HasComponent<Temp>(edge);
                if (!JunctionProfile.IncludeNeighbor(preview, temp, EntityManager.HasComponent<Hidden>(edge),
                      temp && (EntityManager.GetComponentData<Temp>(edge).m_Flags & (TempFlags.Delete | TempFlags.Hidden)) != 0)) continue;
                var ends = EntityManager.GetComponentData<Edge>(edge);
                m_JoiningEdges.Add(edge);
                if (ends.m_Start == vertex && EntityManager.HasComponent<StartNodeGeometry>(edge))
                    other = EntityManager.GetComponentData<StartNodeGeometry>(edge).m_Geometry;
                else if (ends.m_End == vertex && EntityManager.HasComponent<EndNodeGeometry>(edge))
                    other = EntityManager.GetComponentData<EndNodeGeometry>(edge).m_Geometry;
                else through = true;
            }

            int neighbors = m_JoiningEdges.Count;
            if (neighbors == 0) return default;
            // Road connections can be in the middle of an edge. Its native
            // boundary is available even before the path has a usable lip.
            foreach (var edge in m_JoiningEdges)
            {
                if (!EntityManager.HasComponent<Road>(edge) || !EntityManager.HasComponent<EdgeGeometry>(edge)) continue;
                var curve = EntityManager.GetComponentData<Curve>(self).m_Bezier;
                bool start = EntityManager.GetComponentData<Edge>(self).m_Start == vertex;
                if (RoadProfile.TrySidewalk(EntityManager.GetComponentData<EdgeGeometry>(edge),
                    start ? curve.a : curve.d, IntoEdge(self,vertex), style.Width,
                    start ? style.Shift : -style.Shift, out var sidewalk)) return sidewalk;
            }
            if (neighbors >= 2 && !through && EntityManager.HasComponent<Node>(vertex))
            {
                var point = EntityManager.GetComponentData<Node>(vertex).m_Position.xz;
                var current = ArmAt(self, vertex, point, style);
                // Keep mixed vanilla junctions on the native opening logic below.
                m_Arms.Clear();
                m_Arms.Add(current);
                foreach (var edge in m_JoiningEdges)
                {
                    if (!IsStairArm(edge)) break;
                    m_Arms.Add(ArmAt(edge, vertex, point, AdjacentStyle(edge)));
                }
                if (m_Arms.Count == neighbors + 1)
                {
                    if (neighbors == 2 && StairGeometry.TryTee(point, current, m_Arms[1], m_Arms[2], out var tee)) return tee;
                    if (neighbors == 3 && StairGeometry.TryCross(point, current, m_Arms[1], m_Arms[2], m_Arms[3], out var cross)) return cross;
                    if (StairGeometry.TryFan(point, m_Arms, out var fan)) return fan;
                }
            }

            var neighbor = m_JoiningEdges[0];
            if (neighbors == 1 && !through && IsStairArm(neighbor) && EntityManager.HasComponent<Node>(vertex))
            {
                var point = EntityManager.GetComponentData<Node>(vertex).m_Position.xz;
                var adjacent = AdjacentStyle(neighbor);
                var deck = EntityManager.GetComponentData<Curve>(neighbor).m_Bezier;
                var current = ArmAt(self, vertex, point, style, grounded);
                var next = ArmAt(neighbor, vertex, point, adjacent, OnGround(deck));
                StairGeometry.DeckFinish? bridge = null;
                if (!next.IsFlight)
                    bridge = new StairGeometry.DeckFinish(adjacent.DeckMap,deck);
                return StairGeometry.TurnLanding(point, current, next, bridge);
            }

            // Use the actual rendered path lip on a simple permanent join. For
            // intersections each branch has a different lip, so use our own.
            if (!preview && neighbors == 1 && !through && !EntityManager.HasComponent<Road>(neighbor) && ValidLip(other))
                node = other;
            if (!preview && neighbors >= 2 && !EntityManager.HasComponent<Hidden>(self) &&
                TryOpening(self, vertex, style, out var opening)) return opening;
            if (!ValidLip(node))
            {
                var axis = IntoEdge(self, vertex);
                if (style.Repair && EntityManager.HasComponent<Node>(vertex))
                {
                    var p = EntityManager.GetComponentData<Node>(vertex).m_Position.xz;
                    var side = new float2(axis.y, -axis.x) * math.min(1.5f, style.Width / 2);
                    return new StairGeometry.Join(p - side, p + side, false, repair: true);
                }
                bool atStart = EntityManager.GetComponentData<Edge>(self).m_Start == vertex;
                var route = EntityManager.GetComponentData<Curve>(self).m_Bezier;
                return StairGeometry.UnresolvedJoin((atStart ? route.a : route.d).xz, axis,
                    style.Width, atStart ? style.Shift : -style.Shift);
            }
            float2? center = neighbors > 1 && !through ? node.m_Middle.d.xz : (float2?)null;
            return new StairGeometry.Join(node.m_Left.m_Left.d.xz, node.m_Right.m_Right.d.xz,
                                          neighbors == 1 && !through, center, repair: style.Repair);
        }

        private bool IsStairArm(Entity edge) =>
            EntityManager.HasComponent<Curve>(edge) && EntityManager.HasComponent<PrefabRef>(edge) &&
            EntityManager.GetComponentData<PrefabRef>(edge).m_Prefab == m_Prefabs.StairEntity;

        // Reading an adjacent edge must not add components while resolving a seam.
        private StairStyle AdjacentStyle(Entity edge)
        {
            if (EntityManager.HasComponent<Temp>(edge)) return StyleFor(edge, true);
            if (EntityManager.HasComponent<StairStyle>(edge)) return EntityManager.GetComponentData<StairStyle>(edge);
            if (m_Visuals.TryGetValue(edge, out var old)) return old.Style;
            return m_Refresh ? default : m_Panel.Selection;
        }

        private StairGeometry.JunctionArm ArmAt(Entity edge, Entity vertex, float2 point, StairStyle style, bool grounded = false)
        {
            bool start = EntityManager.GetComponentData<Edge>(edge).m_Start == vertex;
            var route = EntityManager.GetComponentData<Curve>(edge).m_Bezier;
            float length = Colossal.Mathematics.MathUtils.Length(route.xz);
            return new StairGeometry.JunctionArm(IntoEdge(edge, vertex), style.Width,
                start ? style.Shift : -style.Shift, (start ? route.a.xz : route.d.xz) - point, style.Rail,
                length, !StairGeometry.IsLevel(route.d.y - route.a.y, length, style.Mode, grounded));
        }

        private float2 IntoEdge(Entity edge, Entity vertex)
        {
            var curve = EntityManager.GetComponentData<Curve>(edge).m_Bezier;
            bool start = EntityManager.GetComponentData<Edge>(edge).m_Start == vertex;
            return start ? math.normalizesafe(curve.b.xz - curve.a.xz, math.normalizesafe(curve.d.xz - curve.a.xz))
                         : math.normalizesafe(curve.c.xz - curve.d.xz, math.normalizesafe(curve.a.xz - curve.d.xz));
        }

        private static bool ValidLip(EdgeNodeGeometry node)
        {
            float2 a = node.m_Left.m_Left.d.xz;
            float2 b = node.m_Right.m_Right.d.xz;
            return node.m_Left.m_Length.x >= 0 && node.m_Right.m_Length.y >= 0 &&
                   math.all(math.isfinite(a)) && math.all(math.isfinite(b)) && math.distancesq(a, b) > 0.01f;
        }
    }
}
