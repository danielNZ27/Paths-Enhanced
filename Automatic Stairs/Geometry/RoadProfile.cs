using Colossal.Mathematics;
using Game.Net;
using Unity.Mathematics;

namespace Automatic_Stairs
{
    // Pavement Path connects to the road's side connection, which can be
    // inside the sidewalk. The rail belongs at the outer edge of the pavement.
    internal static class RoadProfile
    {
        internal static bool TrySidewalk(EdgeGeometry road, float3 end, float2 inward,
            float width, float shift, out StairGeometry.Join join)
        {
            join = default;
            float2 right = new float2(inward.y, -inward.x);
            float2 center = end.xz + right * shift;
            float best = float.PositiveInfinity;
            float nearest = float.PositiveInfinity;
            Bezier4x3 boundary = default;
            void Consider(Bezier4x3 side, float sign)
            {
                float distance = MathUtils.Distance(side.xz, center, out float t);
                var tangent = math.normalizesafe(MathUtils.Tangent(side.xz,t));
                if (math.lengthsq(tangent)<0.99f || math.abs(MathUtils.Position(side,t).y - end.y) > 1f) return;
                nearest = math.min(nearest,distance);
                if (!(distance < best) || sign * math.dot(new float2(tangent.y,-tangent.x), inward) < 0.5f) return;
                best = distance;
                boundary = side;
            }
            Consider(road.m_Start.m_Left,-1);
            Consider(road.m_Start.m_Right,1);
            Consider(road.m_End.m_Left,-1);
            Consider(road.m_End.m_Right,1);
            // Never pull a path that heads into traffic across the entire
            // carriageway to the opposite sidewalk.
            if (!math.isfinite(best) || best > nearest + 0.1f) return false;

            // Intersect both rails separately, including angled approaches.
            // Extrapolate the tangent at a cut between the two road segments.
            float Depth(float2 origin)
            {
                float depth = 0;
                for (int i = 0; i < 3; i++)
                {
                    MathUtils.Distance(boundary.xz,origin + inward * depth,out float t);
                    float2 tangent = math.normalizesafe(MathUtils.Tangent(boundary.xz,t));
                    float2 normal = new float2(tangent.y,-tangent.x);
                    float slope = math.dot(normal,inward);
                    if (math.abs(slope) < 0.5f) return float.NaN;
                    depth = math.dot(MathUtils.Position(boundary.xz,t)-origin,normal)/slope;
                }
                return depth;
            }
            float2 left = center - right * (width*0.5f), other = center + right * (width*0.5f);
            float l = Depth(left), r = Depth(other);
            if (!math.all(math.isfinite(new float2(l,r))) || math.min(l,r) < -width ||
                math.max(l,r) > best + width) return false;
            left += inward*l;
            other += inward*r;
            join = new StairGeometry.Join(left,other,junction:true,cornerPad:math.max(0,math.max(l,r))+0.25f,
                posts:new float4(left+inward*0.1f,other+inward*0.1f));
            return true;
        }

        // Test the same strips used for terrain clipping and selection. The
        // lateral limits come from the road's vehicle lanes, excluding sidewalks.
        internal static bool Overlaps(float3[] outline, Bezier4x3 road, float2 limits, float clearance)
        {
            float radius = math.cmax(math.abs(limits));
            for (int i = 0; i < outline.Length / 2 - 1; i++)
            {
                int j = outline.Length - 1 - i;
                float3 a = outline[i], b = outline[i+1], c = outline[j-1], d = outline[j];
                int count = math.max(1,(int)math.ceil(math.max(math.distance(a.xz,b.xz),math.distance(c.xz,d.xz))));
                for (int k = 0; k <= count; k++)
                {
                    float f = (float)k / count;
                    var left = math.lerp(a,b,f);
                    var right = math.lerp(d,c,f);
                    int across = math.max(1,(int)math.ceil(math.distance(left.xz,right.xz)));
                    for (int s = 0; s <= across; s++)
                    {
                        float3 point = math.lerp(left,right,(float)s/across);
                        if (MathUtils.Distance(road.xz,point.xz,out float t) > radius) continue;
                        float3 middle = MathUtils.Position(road,t);
                        float height = point.y - middle.y;
                        if (height < -1f || height >= clearance) continue;
                        float2 tangent = math.normalizesafe(MathUtils.Tangent(road.xz,t));
                        float offset = math.dot(point.xz-middle.xz,new float2(tangent.y,-tangent.x));
                        if (offset > limits.x && offset < limits.y) return true;
                    }
                }
            }
            return false;
        }
    }
}
