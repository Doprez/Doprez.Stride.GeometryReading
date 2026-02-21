using System.Buffers;
using Stride.Core.Mathematics;
using Stride.Graphics;

namespace Doprez.Stride.GeometryReading;

/// <summary>
/// Holds extracted geometry data (vertex positions and triangle indices) with automatic memory pooling.
/// Vertices and indices are stored in <see cref="ArrayPool{T}"/>-backed buffers for reduced GC pressure.
/// <para>
/// Always call <see cref="Dispose"/> when done to return pooled memory.
/// Do not use any <see cref="Points"/>, <see cref="Indices"/>, or array properties after disposal.
/// </para>
/// </summary>
public class GeometryData : IDisposable
{
    private const int DefaultCapacity = 64;

    private BoundingBox _boundingBox = BoundingBox.Empty;

    private Vector3[] _points = Array.Empty<Vector3>();
    private int[] _indices = Array.Empty<int>();
    private bool _pointsFromPool;
    private bool _indicesFromPool;

    /// <summary>
    /// The axis-aligned bounding box enclosing all points in this geometry.
    /// Updated automatically as geometry is appended.
    /// </summary>
    public BoundingBox BoundingBox
    {
        get => _boundingBox;
        private set => _boundingBox = value;
    }

    /// <summary>
    /// The number of valid vertex positions stored in this geometry.
    /// </summary>
    public int PointCount { get; private set; }

    /// <summary>
    /// The number of valid indices stored in this geometry.
    /// </summary>
    public int IndexCount { get; private set; }

    /// <summary>
    /// A read-only span over the valid vertex positions. Length equals <see cref="PointCount"/>.
    /// </summary>
    public ReadOnlySpan<Vector3> Points => new(_points, 0, PointCount);

    /// <summary>
    /// A read-only span over the valid indices. Length equals <see cref="IndexCount"/>.
    /// </summary>
    public ReadOnlySpan<int> Indices => new(_indices, 0, IndexCount);

    /// <summary>
    /// Direct access to the backing vertex array. The array length may exceed <see cref="PointCount"/> due to pool rounding.
    /// Only elements <c>[0..PointCount)</c> are valid. Do not hold a reference past <see cref="Dispose"/>.
    /// </summary>
    [Obsolete("Prefer using the Points ReadOnlySpan property for safe access. This property exposes the pooled backing array.")]
    public Vector3[] PointsArray => _points;

    /// <summary>
    /// Direct access to the backing index array. The array length may exceed <see cref="IndexCount"/> due to pool rounding.
    /// Only elements <c>[0..IndexCount)</c> are valid. Do not hold a reference past <see cref="Dispose"/>.
    /// </summary>
    [Obsolete("Prefer using the Indices ReadOnlySpan property for safe access. This property exposes the pooled backing array.")]
    public int[] IndicesArray => _indices;

    /// <summary>
    /// Appends all geometry from another <see cref="GeometryData"/> instance, rebasing indices.
    /// </summary>
    /// <param name="other">The source geometry to append.</param>
    public void AppendOther(GeometryData other)
    {
        var otherPointCount = other.PointCount;
        var otherIndexCount = other.IndexCount;

        if (otherPointCount == 0 && otherIndexCount == 0)
            return;

        EnsurePointCapacity(otherPointCount);
        EnsureIndexCapacity(otherIndexCount);

        var vbase = PointCount;
        if (otherPointCount > 0)
        {
            Array.Copy(other._points, 0, _points, PointCount, otherPointCount);
            PointCount += otherPointCount;

            if (vbase == 0)
            {
                _boundingBox = other._boundingBox;
            }
            else
            {
                BoundingBox.Merge(ref _boundingBox, ref other._boundingBox, out _boundingBox);
            }
        }

        if (otherIndexCount > 0)
        {
            var destIndexStart = IndexCount;
            var destIndices = _indices;
            var sourceIndices = other._indices;
            for (var i = 0; i < otherIndexCount; i++)
            {
                destIndices[destIndexStart + i] = sourceIndices[i] + vbase;
            }
            IndexCount += otherIndexCount;
        }
    }

    /// <summary>
    /// Appends vertices and indices, transforming vertex positions by <paramref name="objectTransform"/>.
    /// </summary>
    /// <param name="vertices">The source vertex positions.</param>
    /// <param name="indices">The source triangle indices.</param>
    /// <param name="objectTransform">The matrix to transform each vertex by.</param>
    /// <param name="isLeftHanded">If <c>true</c>, reverses triangle winding order to left-handed.</param>
    public void AppendArrays(Vector3[] vertices, int[] indices, Matrix objectTransform, bool isLeftHanded = true)
    {
        AppendArrays(vertices.AsSpan(), indices.AsSpan(), objectTransform, isLeftHanded);
    }

    /// <summary>
    /// Appends vertices and indices, transforming vertex positions by <paramref name="objectTransform"/>.
    /// </summary>
    /// <param name="vertices">The source vertex positions.</param>
    /// <param name="indices">The source triangle indices.</param>
    /// <param name="objectTransform">The matrix to transform each vertex by.</param>
    /// <param name="isLeftHanded">If <c>true</c>, reverses triangle winding order to left-handed.</param>
    public void AppendArrays(ReadOnlySpan<Vector3> vertices, ReadOnlySpan<int> indices, Matrix objectTransform, bool isLeftHanded = true)
    {
        EnsurePointCapacity(vertices.Length);
        EnsureIndexCapacity(indices.Length);

        var vbase = PointCount;
        for (var i = 0; i < vertices.Length; i++)
        {
            var vertex = Vector3.Transform(vertices[i], objectTransform).XYZ();
            _points[PointCount++] = vertex;
            BoundingBox.Merge(ref _boundingBox, ref vertex, out _boundingBox);
        }

        AppendIndicesInternal(indices, vbase, isLeftHanded);
    }

    /// <summary>
    /// Appends vertices and indices without applying a transform.
    /// </summary>
    /// <param name="vertices">The source vertex positions (already in desired space).</param>
    /// <param name="indices">The source triangle indices.</param>
    /// <param name="isLeftHanded">If <c>true</c>, reverses triangle winding order to left-handed.</param>
    public void AppendArrays(Vector3[] vertices, int[] indices, bool isLeftHanded = true)
    {
        AppendArrays(vertices.AsSpan(), indices.AsSpan(), isLeftHanded);
    }

    /// <summary>
    /// Appends vertices and indices without applying a transform.
    /// </summary>
    /// <param name="vertices">The source vertex positions (already in desired space).</param>
    /// <param name="indices">The source triangle indices.</param>
    /// <param name="isLeftHanded">If <c>true</c>, reverses triangle winding order to left-handed.</param>
    public void AppendArrays(ReadOnlySpan<Vector3> vertices, ReadOnlySpan<int> indices, bool isLeftHanded = true)
    {
        EnsurePointCapacity(vertices.Length);
        EnsureIndexCapacity(indices.Length);

        var vbase = PointCount;
        for (var i = 0; i < vertices.Length; i++)
        {
            var vertex = vertices[i];
            _points[PointCount++] = vertex;
            BoundingBox.Merge(ref _boundingBox, ref vertex, out _boundingBox);
        }

        AppendIndicesInternal(indices, vbase, isLeftHanded);
    }

    /// <summary>
    /// Appends local mesh data transformed by an object transform matrix.
    /// </summary>
    /// <param name="meshData">The geometric mesh data to append.</param>
    /// <param name="objectTransform">The matrix to transform each vertex position by.</param>
    public void AppendMeshData(GeometricMeshData<VertexPositionNormalTexture> meshData, Matrix objectTransform)
    {
        EnsurePointCapacity(meshData.Vertices.Length);
        EnsureIndexCapacity(meshData.Indices.Length);

        var vbase = PointCount;
        for (var i = 0; i < meshData.Vertices.Length; i++)
        {
            var point = meshData.Vertices[i];
            point.Position = Vector3.Transform(point.Position, objectTransform).XYZ();
            _points[PointCount++] = point.Position;
            BoundingBox.Merge(ref _boundingBox, ref point.Position, out _boundingBox);
        }

        AppendIndicesInternal(meshData.Indices, vbase, meshData.IsLeftHanded);
    }

    /// <summary>
    /// Shared helper to append indices with optional left-handed winding reversal.
    /// </summary>
    private void AppendIndicesInternal(ReadOnlySpan<int> indices, int vbase, bool isLeftHanded)
    {
        if (isLeftHanded)
        {
            for (var i = 0; i < indices.Length; i += 3)
            {
                _indices[IndexCount++] = indices[i] + vbase;
                _indices[IndexCount++] = indices[i + 2] + vbase;
                _indices[IndexCount++] = indices[i + 1] + vbase;
            }
        }
        else
        {
            for (var i = 0; i < indices.Length; i++)
            {
                _indices[IndexCount++] = indices[i] + vbase;
            }
        }
    }

    public void Dispose()
    {
        ReturnPoints();
        ReturnIndices();
        _points = Array.Empty<Vector3>();
        _indices = Array.Empty<int>();
        _pointsFromPool = false;
        _indicesFromPool = false;
        PointCount = 0;
        IndexCount = 0;
        _boundingBox = BoundingBox.Empty;
    }

    private void EnsurePointCapacity(int additional)
    {
        var required = PointCount + additional;
        if (required <= _points.Length)
            return;

        var newSize = CalculateNewSize(_points.Length, required);
        ResizePoints(newSize);
    }

    private void EnsureIndexCapacity(int additional)
    {
        var required = IndexCount + additional;
        if (required <= _indices.Length)
            return;

        var newSize = CalculateNewSize(_indices.Length, required);
        ResizeIndices(newSize);
    }

    private void ResizePoints(int newSize)
    {
        var newArray = ArrayPool<Vector3>.Shared.Rent(newSize);
        if (PointCount > 0)
        {
            Array.Copy(_points, 0, newArray, 0, PointCount);
        }

        ReturnPoints();
        _points = newArray;
        _pointsFromPool = true;
    }

    private void ResizeIndices(int newSize)
    {
        var newArray = ArrayPool<int>.Shared.Rent(newSize);
        if (IndexCount > 0)
        {
            Array.Copy(_indices, 0, newArray, 0, IndexCount);
        }

        ReturnIndices();
        _indices = newArray;
        _indicesFromPool = true;
    }

    private void ReturnPoints()
    {
        if (_pointsFromPool && _points.Length > 0)
        {
            ArrayPool<Vector3>.Shared.Return(_points, clearArray: false);
        }
    }

    private void ReturnIndices()
    {
        if (_indicesFromPool && _indices.Length > 0)
        {
            ArrayPool<int>.Shared.Return(_indices, clearArray: false);
        }
    }

    private static int CalculateNewSize(int current, int required)
    {
        var size = current == 0 ? DefaultCapacity : current;
        while (size < required)
        {
            size *= 2;
        }

        return size;
    }
}
