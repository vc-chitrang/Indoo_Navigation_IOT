using UnityEngine;

namespace FloorPlanWallGen
{
    public enum WallOrientation { Horizontal, Vertical }

    public class WallSegment
    {
        public Vector3 StartWorld;
        public Vector3 EndWorld;
        public WallOrientation Orientation;
        public float LengthMetres;
    }
}
