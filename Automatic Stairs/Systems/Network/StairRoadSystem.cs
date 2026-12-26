using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Automatic_Stairs
{
    // Native validation permits shared nodes. A ground-level course split
    // at both sidewalks can therefore run straight through a carriageway.
    public partial class StairRoadSystem : GameSystemBase
    {
        private EntityQuery m_Previews;
        private StairPrefabSystem m_Prefabs;
        private StairRenderSystem m_Render;
        private Game.Net.SearchSystem m_Search;
        private ValidationSystem.Components m_Validation;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_Prefabs = World.GetOrCreateSystemManaged<StairPrefabSystem>();
            m_Render = World.GetOrCreateSystemManaged<StairRenderSystem>();
            m_Search = World.GetOrCreateSystemManaged<Game.Net.SearchSystem>();
            m_Validation = World.GetOrCreateSystemManaged<ValidationSystem.Components>();
            m_Previews = GetEntityQuery(ComponentType.ReadOnly<Temp>(), ComponentType.ReadOnly<Edge>(),
                ComponentType.ReadOnly<PrefabRef>(), ComponentType.ReadOnly<Curve>(),
                ComponentType.ReadOnly<StartNodeGeometry>(), ComponentType.ReadOnly<EndNodeGeometry>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Road>());
            RequireForUpdate(m_Previews);
        }

        protected override void OnUpdate()
        {
            Entity prefab = m_Prefabs.StairEntity;
            if (!m_Validation.m_ErrorMap.IsCreated || !EntityManager.HasComponent<NetGeometryData>(prefab)) return;
            float surface = EntityManager.GetComponentData<NetGeometryData>(prefab).m_DefaultSurfaceHeight.max;
            using var previews = m_Previews.ToEntityArray(Allocator.Temp);
            foreach (var edge in previews)
            {
                if (EntityManager.GetComponentData<PrefabRef>(edge).m_Prefab != prefab) continue;
                var flags = EntityManager.GetComponentData<Temp>(edge).m_Flags;
                const TempFlags exclude = TempFlags.Delete | TempFlags.Hidden | TempFlags.Select | TempFlags.Cancel;
                if ((flags & (TempFlags.Create | exclude)) != TempFlags.Create) continue;
                var outline = m_Render.PreviewOutline(edge,surface);
                if (outline == null) continue;
                var check = new Crossing { Manager = EntityManager, Outline = outline,
                    Min = outline[0].xz, Max = outline[0].xz };
                foreach (var p in outline)
                {
                    check.Min = math.min(check.Min,p.xz);
                    check.Max = math.max(check.Max,p.xz);
                }
                var tree = m_Search.GetNetSearchTree(true,out var deps);
                deps.Complete();
                tree.Iterate(ref check);
                if (!check.Blocked) continue;
                // Participate in the game's normal red preview and apply check.
                // ValidationSystem.Components clears it on the next valid stroke.
                m_Validation.m_ErrorMapDeps.Complete();
                if (!m_Validation.m_ErrorMap.TryGetValue(edge,out var previous) || previous < ErrorSeverity.Error)
                    m_Validation.m_ErrorMap[edge] = ErrorSeverity.Error;
            }
        }

        private struct Crossing : Colossal.Collections.INativeQuadTreeIterator<Entity, QuadTreeBoundsXZ>
        {
            public EntityManager Manager;
            public float3[] Outline;
            public float2 Min, Max;
            public bool Blocked;

            public bool Intersect(QuadTreeBoundsXZ bounds) => !Blocked &&
                math.all(bounds.m_Bounds.min.xz <= Max) && math.all(bounds.m_Bounds.max.xz >= Min);

            public void Iterate(QuadTreeBoundsXZ bounds, Entity entity)
            {
                // Include hidden originals while a snap previews their replacement.
                if (!Intersect(bounds) || !Manager.HasComponent<Road>(entity) ||
                    !Manager.HasComponent<Curve>(entity) || !Manager.HasComponent<Composition>(entity) ||
                    Manager.HasComponent<Deleted>(entity) || Manager.HasComponent<Temp>(entity)) return;
                var id = Manager.GetComponentData<Composition>(entity).m_Edge;
                if (!Manager.HasComponent<NetCompositionData>(id) || !Manager.HasBuffer<NetCompositionLane>(id)) return;
                float2 limits = new float2(float.PositiveInfinity,float.NegativeInfinity);
                foreach (var lane in Manager.GetBuffer<NetCompositionLane>(id,true))
                {
                    if ((lane.m_Flags & (LaneFlags.Road | LaneFlags.Parking)) == 0 ||
                        (lane.m_Flags & (LaneFlags.Master | LaneFlags.Virtual)) != 0 ||
                        !Manager.HasComponent<NetLaneData>(lane.m_Lane)) continue;
                    float half = Manager.GetComponentData<NetLaneData>(lane.m_Lane).m_Width*0.5f;
                    limits.x = math.min(limits.x,lane.m_Position.x-half);
                    limits.y = math.max(limits.y,lane.m_Position.x+half);
                }
                if (limits.y <= limits.x) return;
                float clearance = Manager.GetComponentData<NetCompositionData>(id).m_HeightRange.max;
                Blocked = RoadProfile.Overlaps(Outline,Manager.GetComponentData<Curve>(entity).m_Bezier,
                    limits,math.max(1f,clearance));
            }
        }
    }
}
