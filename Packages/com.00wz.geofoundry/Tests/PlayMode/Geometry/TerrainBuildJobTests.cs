using System.Collections;
using System.Threading;
using NUnit.Framework;
using GeoFoundry.Core;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Core.Ground;
using GeoFoundry.Geometry;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace GeoFoundry.Tests.PlayMode.Geometry
{
    /// <summary>
    /// Schedules <see cref="TerrainBuildJob"/> via <c>Schedule()</c> and awaits it with
    /// <see cref="JobHandleAwaitExtensions.WaitNonBlockingAsync"/>, like
    /// <see cref="SurfaceBuildJobTests"/>/<see cref="BuildingBuildJobTests"/>. Uses a small synthetic 2×2-segment
    /// <see cref="GroundGrid"/> with known heights/normals and compares the job output with direct calls to
    /// <see cref="GroundGrid.WorldFromGridCorner"/> (the same math the job uses).
    /// </summary>
    public sealed class TerrainBuildJobTests
    {
        private const int N = 2; // 2×2 segments: 3×3 = 9 vertices, 2×2×6 = 24 indices.
        private static readonly MercatorPivot Pivot = MercatorPivot.FromLonLat(37, 55);

        [UnityTest]
        public IEnumerator ScheduledJob_ProducesExpectedGridMeshAndNormals() => Run(async ct =>
        {
            int vps = N + 1;
            var heights = new NativeArray<float>(vps * vps, Allocator.TempJob);
            var normals = new NativeArray<Vector3>(vps * vps, Allocator.TempJob);
            for (int j = 0; j < vps; j++)
            for (int i = 0; i < vps; i++)
            {
                int idx = j * vps + i;
                heights[idx] = i + j * 10f;
                // Varied (not all +Y) normals to check a real pass-through rather than a constant.
                normals[idx] = new Vector3(0.1f * i, 1f, 0.1f * j).normalized;
            }

            var bounds = new double4(0, 0, 100, 100);
            var grid = new GroundGrid(N, heights, normals, bounds);

            var positions = new NativeList<float3>(Allocator.TempJob);
            var normalsOut = new NativeList<float3>(Allocator.TempJob);
            var uvs = new NativeList<float2>(Allocator.TempJob);
            var triangles = new NativeList<int>(Allocator.TempJob);
            try
            {
                var job = new TerrainBuildJob
                {
                    Grid = grid,
                    LocalFrame = Pivot,
                    Positions = positions,
                    Normals = normalsOut,
                    Uvs = uvs,
                    Triangles = triangles,
                };

                JobHandle handle = job.Schedule();
                bool completed = await handle.WaitNonBlockingAsync(ct);
                Assert.That(completed, Is.True);

                Assert.That(positions.Length, Is.EqualTo(vps * vps));
                Assert.That(normalsOut.Length, Is.EqualTo(vps * vps));
                Assert.That(uvs.Length, Is.EqualTo(vps * vps));
                Assert.That(triangles.Length, Is.EqualTo(N * N * 6));

                for (int j = 0; j < vps; j++)
                for (int i = 0; i < vps; i++)
                {
                    int idx = j * vps + i;
                    Vector3 expectedPos = grid.WorldFromGridCorner(i, j, Pivot);
                    Assert.That(positions[idx].x, Is.EqualTo(expectedPos.x).Within(1e-3f));
                    Assert.That(positions[idx].y, Is.EqualTo(expectedPos.y).Within(1e-3f));
                    Assert.That(positions[idx].z, Is.EqualTo(expectedPos.z).Within(1e-3f));

                    Vector3 expectedNormal = normals[idx];
                    Assert.That(normalsOut[idx].x, Is.EqualTo(expectedNormal.x).Within(1e-5f));
                    Assert.That(normalsOut[idx].y, Is.EqualTo(expectedNormal.y).Within(1e-5f));
                    Assert.That(normalsOut[idx].z, Is.EqualTo(expectedNormal.z).Within(1e-5f));

                    Assert.That(uvs[idx].x, Is.EqualTo((float)i / N).Within(1e-5f));
                    Assert.That(uvs[idx].y, Is.EqualTo((float)j / N).Within(1e-5f));
                }

                for (int i = 0; i < triangles.Length; i++)
                    Assert.That(triangles[i], Is.InRange(0, vps * vps - 1));

                // Full async pipeline: a single MeshRange over the whole buffer (see BuildTerrainMeshAsync).
                var ranges = new NativeArray<MeshRange>(new[] { new MeshRange(0, positions.Length, 0, triangles.Length) }, Allocator.Temp);
                var meshes = MeshAssembler.BuildMeshes(
                    positions.AsArray(), normalsOut.AsArray(), uvs.AsArray(), triangles.AsArray(), ranges);
                ranges.Dispose();

                Assert.That(meshes.Length, Is.EqualTo(1));
                Assert.That(meshes[0].vertexCount, Is.EqualTo(vps * vps));
                Assert.That(meshes[0].triangles.Length, Is.EqualTo(N * N * 6));
                Object.DestroyImmediate(meshes[0]);
            }
            finally
            {
                heights.Dispose();
                normals.Dispose();
                positions.Dispose();
                normalsOut.Dispose();
                uvs.Dispose();
                triangles.Dispose();
            }
        });

        [UnityTest]
        public IEnumerator ScheduledJob_NoNormalsCreated_FallsBackToUp() => Run(async ct =>
        {
            int vps = N + 1;
            var heights = new NativeArray<float>(vps * vps, Allocator.TempJob);
            var bounds = new double4(0, 0, 100, 100);
            // "No normals" for the job is a valid zero-length array, not default: the Job System requires all
            // NativeContainer fields (including those nested in GroundGrid) to be constructed at Schedule() time;
            // default(NativeArray<Vector3>) in a job field throws InvalidOperationException at Schedule() instead
            // of reaching the fallback branch in Execute().
            var emptyNormals = new NativeArray<Vector3>(0, Allocator.TempJob);
            var grid = new GroundGrid(N, heights, emptyNormals, bounds);

            var positions = new NativeList<float3>(Allocator.TempJob);
            var normalsOut = new NativeList<float3>(Allocator.TempJob);
            var uvs = new NativeList<float2>(Allocator.TempJob);
            var triangles = new NativeList<int>(Allocator.TempJob);
            try
            {
                var job = new TerrainBuildJob
                {
                    Grid = grid,
                    LocalFrame = Pivot,
                    Positions = positions,
                    Normals = normalsOut,
                    Uvs = uvs,
                    Triangles = triangles,
                };

                JobHandle handle = job.Schedule();
                bool completed = await handle.WaitNonBlockingAsync(ct);
                Assert.That(completed, Is.True);

                for (int i = 0; i < normalsOut.Length; i++)
                {
                    Assert.That(normalsOut[i].x, Is.EqualTo(0f).Within(1e-6f));
                    Assert.That(normalsOut[i].y, Is.EqualTo(1f).Within(1e-6f));
                    Assert.That(normalsOut[i].z, Is.EqualTo(0f).Within(1e-6f));
                }
            }
            finally
            {
                heights.Dispose();
                emptyNormals.Dispose();
                positions.Dispose();
                normalsOut.Dispose();
                uvs.Dispose();
                triangles.Dispose();
            }
        });

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(8)]
        [TestCase(128)]
        public void ScheduledJob_SkirtsCoverEveryBoundarySegmentAndFaceOutward(int n)
        {
            const float depth = 75f;
            int vps = n + 1;
            int surfaceVertexCount = vps * vps;
            var heightValues = new float[surfaceVertexCount];
            var normalValues = new Vector3[surfaceVertexCount];
            for (int j = 0; j < vps; j++)
            for (int i = 0; i < vps; i++)
            {
                heightValues[j * vps + i] = -20f + i * 3f + j * j * 2f;
                normalValues[j * vps + i] = Vector3.up;
            }

            using var heights = new NativeArray<float>(heightValues, Allocator.TempJob);
            using var normals = new NativeArray<Vector3>(normalValues, Allocator.TempJob);
            var pivot = new MercatorPivot(new double2(1000, 2000));
            var grid = new GroundGrid(n, heights, normals, new double4(1000, 2000, 1100, 2080));
            using var positions = new NativeList<float3>(Allocator.TempJob);
            using var normalsOut = new NativeList<float3>(Allocator.TempJob);
            using var uvs = new NativeList<float2>(Allocator.TempJob);
            using var triangles = new NativeList<int>(Allocator.TempJob);
            new TerrainBuildJob
            {
                Grid = grid,
                LocalFrame = pivot,
                SkirtDepthMeters = depth,
                Positions = positions,
                Normals = normalsOut,
                Uvs = uvs,
                Triangles = triangles,
            }.Schedule().Complete();

            Assert.That(positions.Length, Is.EqualTo(surfaceVertexCount + 8 * vps));
            Assert.That(normalsOut.Length, Is.EqualTo(positions.Length));
            Assert.That(uvs.Length, Is.EqualTo(positions.Length));
            Assert.That(triangles.Length, Is.EqualTo(n * n * 6 + 24 * n));

            for (int j = 0; j < vps; j++)
            for (int i = 0; i < vps; i++)
            {
                int index = j * vps + i;
                Assert.That((Vector3)positions[index], Is.EqualTo(grid.WorldFromGridCorner(i, j, pivot)));
                Assert.That((Vector3)normalsOut[index], Is.EqualTo(normals[index]));
                Assert.That(uvs[index], Is.EqualTo(new float2((float)i / n, (float)j / n)));
            }

            // For each perimeter vertex, the wall must start exactly on the ground and extend straight down.
            // Corners belong to two walls, and both walls must meet at the same bottom position.
            var topCopies = new int[surfaceVertexCount];
            for (int i = surfaceVertexCount; i < positions.Length; i += 2)
            {
                float3 top = positions[i];
                float3 bottom = positions[i + 1];
                Assert.That(bottom, Is.EqualTo(top - new float3(0, depth, 0)));
                Assert.That(normalsOut[i].y, Is.Zero);
                Assert.That(math.length(normalsOut[i]), Is.EqualTo(1f).Within(1e-6f));
                Assert.That(normalsOut[i + 1], Is.EqualTo(normalsOut[i]));
                int x = (int)math.round(uvs[i].x * n);
                int z = (int)math.round(uvs[i].y * n);
                Assert.That(x == 0 || x == n || z == 0 || z == n, Is.True);
                int gridIndex = z * vps + x;
                Assert.That(top, Is.EqualTo(positions[gridIndex]));
                Assert.That(uvs[i + 1], Is.EqualTo(uvs[gridIndex]));
                topCopies[gridIndex]++;
            }

            for (int j = 0; j < vps; j++)
            for (int i = 0; i < vps; i++)
            {
                int boundarySides = (i == 0 || i == n ? 1 : 0) + (j == 0 || j == n ? 1 : 0);
                Assert.That(topCopies[j * vps + i], Is.EqualTo(boundarySides));
            }

            var boundarySegments = new System.Collections.Generic.HashSet<(int, int)>();
            for (int i = n * n * 6; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Assert.That(a, Is.InRange(surfaceVertexCount, positions.Length - 1));
                Assert.That(b, Is.InRange(surfaceVertexCount, positions.Length - 1));
                Assert.That(c, Is.InRange(surfaceVertexCount, positions.Length - 1));
                float3 faceNormal = math.cross(positions[b] - positions[a], positions[c] - positions[a]);
                Assert.That(math.dot(faceNormal, normalsOut[a]), Is.GreaterThan(0f), "wall winding must face outward");
                float3 center = (positions[a] + positions[b] + positions[c]) / 3f;
                Assert.That(math.dot(normalsOut[a], new float3(center.x - 50f, 0, center.z - 40f)), Is.GreaterThan(0f));

                // One triangle of each wall quad has two top vertices: their UVs identify a unique grid edge.
                if ((a - surfaceVertexCount) % 2 != 0 || (b - surfaceVertexCount) % 2 != 0) continue;
                int start = (int)math.round(uvs[a].y * n) * vps + (int)math.round(uvs[a].x * n);
                int end = (int)math.round(uvs[b].y * n) * vps + (int)math.round(uvs[b].x * n);
                Assert.That(boundarySegments.Add((math.min(start, end), math.max(start, end))), Is.True);
            }
            Assert.That(boundarySegments.Count, Is.EqualTo(4 * n), "each perimeter segment needs a wall");
        }

        // ---- helpers --------------------------------------------------------

        private static IEnumerator Run(System.Func<CancellationToken, Awaitable> body, int timeoutSeconds = 30)
        {
            using var cts = new CancellationTokenSource(timeoutSeconds * 1000);
            var task = body(cts.Token);
            while (!task.GetAwaiter().IsCompleted)
            {
                yield return null;
                if (cts.Token.IsCancellationRequested) Assert.Fail($"Test timed out after {timeoutSeconds}s");
            }
            task.GetAwaiter().GetResult();
        }
    }
}
