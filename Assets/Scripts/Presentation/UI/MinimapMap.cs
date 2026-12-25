using UnityEngine;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The mapping between the plot in world units and the minimap's pixels. The plot is fitted into the box with its
    /// shape kept, and the map's y axis points down as UI Toolkit's does. Plain maths, so it is tested without a scene.
    /// </summary>
    public struct MinimapMap
    {
        public float WorldLeft, WorldBottom, WorldWidth, WorldHeight;
        public float Scale, OffsetX, OffsetY;

        /// <summary>Fits a plot of the given world size, whose lower left corner is at (left, bottom), centred in a box.</summary>
        public static MinimapMap Fit(float left, float bottom, float width, float height, float boxWidth, float boxHeight)
        {
            width = Mathf.Max(0.01f, width);
            height = Mathf.Max(0.01f, height);
            float scale = Mathf.Min(boxWidth / width, boxHeight / height);
            return new MinimapMap
            {
                WorldLeft = left, WorldBottom = bottom, WorldWidth = width, WorldHeight = height,
                Scale = scale,
                OffsetX = (boxWidth - width * scale) * 0.5f,
                OffsetY = (boxHeight - height * scale) * 0.5f,
            };
        }

        public Vector2 WorldToMap(float x, float y)
        {
            return new Vector2(OffsetX + (x - WorldLeft) * Scale, OffsetY + (WorldBottom + WorldHeight - y) * Scale);
        }

        /// <summary>The world point under a map point. Points off the plot are held to its edge, so a click never sends the camera far away.</summary>
        public Vector2 MapToWorld(Vector2 map)
        {
            float x = WorldLeft + (map.x - OffsetX) / Scale;
            float y = WorldBottom + WorldHeight - (map.y - OffsetY) / Scale;
            return new Vector2(Mathf.Clamp(x, WorldLeft, WorldLeft + WorldWidth), Mathf.Clamp(y, WorldBottom, WorldBottom + WorldHeight));
        }
    }
}
