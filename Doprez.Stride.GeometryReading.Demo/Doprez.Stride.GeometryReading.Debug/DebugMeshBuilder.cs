using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;
using Buffer = Stride.Graphics.Buffer;

namespace Doprez.Stride.GeometryReading.Debug;

/// <summary>
/// Static utility for converting <see cref="GeometryData"/> into renderable <see cref="Mesh"/> objects
/// for debug wireframe and solid visualization.
/// </summary>
public static class DebugMeshBuilder
{
    /// <summary>
    /// Builds a wireframe <see cref="Mesh"/> from the given geometry data using <see cref="PrimitiveType.LineList"/>.
    /// Edges are extracted from triangle indices and deduplicated.
    /// </summary>
    /// <param name="graphicsDevice">The graphics device to allocate GPU buffers on.</param>
    /// <param name="geometryData">The source geometry containing vertices and triangle indices.</param>
    /// <param name="color">The wireframe line color.</param>
    /// <returns>A <see cref="Mesh"/> ready for rendering, or <c>null</c> if the geometry has no valid triangles.</returns>
    public static Mesh? BuildWireframeMesh(GraphicsDevice graphicsDevice, GeometryData geometryData, Color3 color)
    {
        var points = geometryData.Points;
        var indices = geometryData.Indices;

        if (points.Length == 0 || indices.Length < 3)
            return null;

        // Collect unique edges from triangles
        var edgeSet = new HashSet<(int, int)>();
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            var i0 = indices[i];
            var i1 = indices[i + 1];
            var i2 = indices[i + 2];

            AddEdge(edgeSet, i0, i1);
            AddEdge(edgeSet, i1, i2);
            AddEdge(edgeSet, i2, i0);
        }

        if (edgeSet.Count == 0)
            return null;

        var color4 = new Color4(color, 1f);
        var vertices = new VertexPositionColor[edgeSet.Count * 2];
        int vi = 0;

        foreach (var (a, b) in edgeSet)
        {
            vertices[vi++] = new VertexPositionColor(points[a], color4);
            vertices[vi++] = new VertexPositionColor(points[b], color4);
        }

        var vertexBuffer = Buffer.Vertex.New(graphicsDevice, vertices, GraphicsResourceUsage.Default);

        var meshDraw = new MeshDraw
        {
            PrimitiveType = PrimitiveType.LineList,
            VertexBuffers = new[] { new VertexBufferBinding(vertexBuffer, VertexPositionColor.Layout, vertices.Length) },
            DrawCount = vertices.Length,
        };

        return new Mesh { Draw = meshDraw, BoundingBox = geometryData.BoundingBox };
    }

    /// <summary>
    /// Builds a solid (translucent) <see cref="Mesh"/> from the given geometry data using <see cref="PrimitiveType.TriangleList"/>.
    /// </summary>
    /// <param name="graphicsDevice">The graphics device to allocate GPU buffers on.</param>
    /// <param name="geometryData">The source geometry containing vertices and triangle indices.</param>
    /// <param name="color">The solid fill color.</param>
    /// <param name="opacity">The alpha/opacity of the fill (0–1).</param>
    /// <returns>A <see cref="Mesh"/> ready for rendering, or <c>null</c> if the geometry has no valid triangles.</returns>
    public static Mesh? BuildSolidMesh(GraphicsDevice graphicsDevice, GeometryData geometryData, Color3 color, float opacity)
    {
        var points = geometryData.Points;
        var indices = geometryData.Indices;

        if (points.Length == 0 || indices.Length < 3)
            return null;

        var color4 = new Color4(color, opacity);
        var indexCount = (indices.Length / 3) * 3; // ensure multiple of 3
        var vertices = new VertexPositionColor[indexCount];

        for (int i = 0; i < indexCount; i++)
        {
            vertices[i] = new VertexPositionColor(points[indices[i]], color4);
        }

        var vertexBuffer = Buffer.Vertex.New(graphicsDevice, vertices, GraphicsResourceUsage.Default);

        var meshDraw = new MeshDraw
        {
            PrimitiveType = PrimitiveType.TriangleList,
            VertexBuffers = new[] { new VertexBufferBinding(vertexBuffer, VertexPositionColor.Layout, vertices.Length) },
            DrawCount = vertices.Length,
        };

        return new Mesh { Draw = meshDraw, BoundingBox = geometryData.BoundingBox };
    }

    private static void AddEdge(HashSet<(int, int)> edgeSet, int a, int b)
    {
        var edge = a < b ? (a, b) : (b, a);
        edgeSet.Add(edge);
    }
}

/// <summary>
/// A vertex type carrying position and color data, suitable for unlit debug rendering.
/// </summary>
public struct VertexPositionColor : IEquatable<VertexPositionColor>
{
    /// <summary>The vertex layout declaration for this vertex type.</summary>
    public static readonly VertexDeclaration Layout = new(
        VertexElement.Position<Vector3>(),
        VertexElement.Color<Color4>()
    );

    /// <summary>The vertex position in world space.</summary>
    public Vector3 Position;

    /// <summary>The vertex color (RGBA).</summary>
    public Color4 Color;

    /// <summary>
    /// Creates a new <see cref="VertexPositionColor"/> with the specified position and color.
    /// </summary>
    public VertexPositionColor(Vector3 position, Color4 color)
    {
        Position = position;
        Color = color;
    }

    public bool Equals(VertexPositionColor other) =>
        Position.Equals(other.Position) && Color.Equals(other.Color);

    public override bool Equals(object? obj) =>
        obj is VertexPositionColor other && Equals(other);

    public override int GetHashCode() =>
        HashCode.Combine(Position, Color);
}
