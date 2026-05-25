using System.Collections.Generic;
using UnityEngine;

namespace FloorPlanWallGen
{
    public static class FloorPlanTextureAnalyzer
    {
        private const int MergeGapPixels = 4;

        /// <summary>
        /// Analyzes a texture and returns detected wall segments in world space.
        /// </summary>
        public static List<WallSegment> Analyze(
            Texture2D tex,
            float pixelsPerMetre,
            int darkThreshold,
            float minLengthMetres)
        {
            int w = tex.width;
            int h = tex.height;
            Color[] pixels = tex.GetPixels();
            bool[,] wallMap = BuildWallMap(pixels, w, h, darkThreshold);

            int minRunPixels = Mathf.Max(1, Mathf.RoundToInt(minLengthMetres * pixelsPerMetre));

            List<WallSegment> segments = new List<WallSegment>();
            segments.AddRange(ExtractHorizontalSegments(wallMap, w, h, minRunPixels, pixelsPerMetre, h));
            segments.AddRange(ExtractVerticalSegments(wallMap, w, h, minRunPixels, pixelsPerMetre, h));

            return segments;
        }

        private static bool[,] BuildWallMap(Color[] pixels, int w, int h, int threshold)
        {
            bool[,] map = new bool[w, h];
            float t = threshold / 255f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = pixels[y * w + x];
                    float grey = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                    map[x, y] = grey < t;
                }
            }

            return map;
        }

        private static List<WallSegment> ExtractHorizontalSegments(
            bool[,] map, int w, int h, int minRun, float ppm, int texHeight)
        {
            var result = new List<WallSegment>();

            for (int y = 0; y < h; y++)
            {
                // Collect raw runs
                var runs = new List<(int start, int end)>();
                int runStart = -1;

                for (int x = 0; x < w; x++)
                {
                    if (map[x, y])
                    {
                        if (runStart < 0) runStart = x;
                    }
                    else
                    {
                        if (runStart >= 0)
                        {
                            runs.Add((runStart, x - 1));
                            runStart = -1;
                        }
                    }
                }
                if (runStart >= 0)
                    runs.Add((runStart, w - 1));

                // Merge gaps
                runs = MergeRuns(runs, MergeGapPixels);

                foreach (var (s, e) in runs)
                {
                    if (e - s + 1 < minRun) continue;

                    float worldZ = (1f - (float)y / texHeight) * (texHeight / ppm);
                    float worldXStart = (float)s / ppm;
                    float worldXEnd = (float)(e + 1) / ppm;
                    float length = worldXEnd - worldXStart;

                    result.Add(new WallSegment
                    {
                        StartWorld = new Vector3(worldXStart, 0, worldZ),
                        EndWorld = new Vector3(worldXEnd, 0, worldZ),
                        Orientation = WallOrientation.Horizontal,
                        LengthMetres = length
                    });
                }
            }

            return result;
        }

        private static List<WallSegment> ExtractVerticalSegments(
            bool[,] map, int w, int h, int minRun, float ppm, int texHeight)
        {
            var result = new List<WallSegment>();

            for (int x = 0; x < w; x++)
            {
                var runs = new List<(int start, int end)>();
                int runStart = -1;

                for (int y = 0; y < h; y++)
                {
                    if (map[x, y])
                    {
                        if (runStart < 0) runStart = y;
                    }
                    else
                    {
                        if (runStart >= 0)
                        {
                            runs.Add((runStart, y - 1));
                            runStart = -1;
                        }
                    }
                }
                if (runStart >= 0)
                    runs.Add((runStart, h - 1));

                runs = MergeRuns(runs, MergeGapPixels);

                foreach (var (s, e) in runs)
                {
                    if (e - s + 1 < minRun) continue;

                    float worldX = (float)x / ppm;
                    // Texture Y=0 is bottom in Unity textures; flip for world Z
                    float worldZStart = (1f - (float)(e + 1) / texHeight) * (texHeight / ppm);
                    float worldZEnd = (1f - (float)s / texHeight) * (texHeight / ppm);
                    float length = worldZEnd - worldZStart;

                    result.Add(new WallSegment
                    {
                        StartWorld = new Vector3(worldX, 0, worldZStart),
                        EndWorld = new Vector3(worldX, 0, worldZEnd),
                        Orientation = WallOrientation.Vertical,
                        LengthMetres = length
                    });
                }
            }

            return result;
        }

        private static List<(int, int)> MergeRuns(List<(int start, int end)> runs, int gap)
        {
            if (runs.Count == 0) return runs;

            var merged = new List<(int, int)>();
            var cur = runs[0];

            for (int i = 1; i < runs.Count; i++)
            {
                if (runs[i].start - cur.end <= gap)
                    cur = (cur.start, runs[i].end);
                else
                {
                    merged.Add(cur);
                    cur = runs[i];
                }
            }
            merged.Add(cur);
            return merged;
        }
    }
}
