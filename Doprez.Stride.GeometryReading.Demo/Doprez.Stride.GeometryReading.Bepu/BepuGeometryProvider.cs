using Stride.BepuPhysics;
using Stride.BepuPhysics.Definitions.Colliders;
using Stride.Core;
using Stride.Core.Diagnostics;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Games;
using Stride.Graphics.GeometricPrimitives;
using Stride.Rendering;

namespace Doprez.Stride.GeometryReading.Bepu;

/// <summary>
/// Reads geometry data from Bepu physics <see cref="StaticComponent"/> colliders on an entity.
/// Supports compound colliders (box, sphere, capsule, cylinder, convex hull) and mesh colliders.
/// </summary>
public class BepuGeometryReader : GeometryReader
{
    /// <summary>
    /// Filter mask to determine which collision layers to include when reading geometry.
    /// Defaults to <see cref="CollisionMask.Everything"/>.
    /// </summary>
    public CollisionMask CollidersToInclude { get; set; } = CollisionMask.Everything;

    private readonly Logger _logger = GlobalLogger.GetLogger(nameof(BepuGeometryReader));

    public override bool TryGetComponent(Entity entity, out EntityComponent component)
    {
        component = entity.Get<StaticComponent>();
        return component != null;
    }

    public override bool TryGetTransformedShapeInfo(Entity entity, out GeometryData shapeData)
    {
        var collidable = entity.Get<CollidableComponent>();

        // Only use StaticColliders for the nav mesh build.
        if (collidable is not StaticComponent)
        {
            _logger.Info($"Entity {entity.Name} does not have a {nameof(StaticComponent)}. Only StaticColliders are supported for navigation mesh generation.");
            shapeData = new();
            return false;
        }

        if (!CollidersToInclude.IsSet(collidable.CollisionLayer))
        {
            _logger.Info($"Entity {entity.Name} is not part of a valid collision layer.");
            shapeData = new();
            return false;
        }

        if (collidable.Collider is CompoundCollider compoundCollider)
        {
            var result = GetCompoundGeometry(compoundCollider, collidable.Entity.Transform.WorldMatrix);
            shapeData = result ?? new();
            return result != null;
        }
        else if (collidable.Collider is MeshCollider meshCollider)
        {
            var result = GetMeshGeometry(meshCollider, collidable.Entity.Transform.WorldMatrix);
            shapeData = result ?? new();
            return result != null;
        }

        _logger.Error($"Problem getting info from collider type {collidable.Collider.GetType().Name} for entity {collidable.Entity.Name}.");
        shapeData = new();
        return false;
    }

    private GeometryData? GetCompoundGeometry(CompoundCollider compoundCollider, Matrix worldTransform)
    {
        var geometry = new GeometryData();

        // Decompose the entity world transform once, outside the loop.
        worldTransform.Decompose(out _, out Matrix worldRotation, out var worldTranslation);
        worldRotation.TranslationVector = worldTranslation;

        foreach (var collider in compoundCollider.Colliders)
        {
            var position = collider.PositionLocal;
            var rotation = collider.RotationLocal;
            var scale = Vector3.One; // Assuming uniform scale.

            Matrix.Transformation(ref scale, ref rotation, ref position, out var localMatrix);
            var colliderTransform = localMatrix * worldRotation;

            if (collider is BoxCollider boxCollider)
            {
                var box = GeometricPrimitive.Cube.New(boxCollider.Size, toLeftHanded: true);
                geometry.AppendMeshData(box, colliderTransform);
            }
            else if (collider is SphereCollider sphereCollider)
            {
                var sphere = GeometricPrimitive.Sphere.New(sphereCollider.Radius, toLeftHanded: true);
                geometry.AppendMeshData(sphere, colliderTransform);
            }
            else if (collider is CapsuleCollider capsuleCollider)
            {
                var capsule = GeometricPrimitive.Capsule.New(capsuleCollider.Radius, capsuleCollider.Length, toLeftHanded: true);
                geometry.AppendMeshData(capsule, colliderTransform);
            }
            else if (collider is CylinderCollider cylinderCollider)
            {
                var cylinder = GeometricPrimitive.Cylinder.New(cylinderCollider.Radius, cylinderCollider.Length, toLeftHanded: true);
                geometry.AppendMeshData(cylinder, colliderTransform);
            }
            else if (collider is ConvexHullCollider convexHullCollider)
            {
                foreach (var mesh in convexHullCollider.Hull.Meshes)
                {
                    foreach (var hull in mesh.Hulls)
                    {
                        var hullIndices = ConvertUIntToIntArray(hull.Indices);
                        geometry.AppendArrays(hull.Points, hullIndices, colliderTransform);
                    }
                }
            }
            else
            {
                // Unsupported collider type
                _logger.Error($"Unsupported collider type {collider.GetType().Name}.");
                return null;
            }
        }

        return geometry;
    }

    private GeometryData? GetMeshGeometry(MeshCollider meshCollider, Matrix worldTransform)
    {
        var geometry = new GeometryData();
        var (vertices, indices) = GetMeshData(meshCollider.Model, Services.GetSafeServiceAs<IGame>());

        if (vertices.Length == 0 || indices.Length == 0)
        {
            _logger.Error($"Model data was invalid and returned an empty array.");
            return null;
        }

        geometry.AppendArrays(vertices, indices, worldTransform);

        return geometry;
    }

    /// <summary>
    /// Converts a <see cref="ReadOnlySpan{T}"/> of <see langword="uint"/> indices to an <see langword="int"/> array
    /// without intermediate LINQ allocations.
    /// </summary>
    private static int[] ConvertUIntToIntArray(ReadOnlySpan<uint> source)
    {
        var result = new int[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            result[i] = (int)source[i];
        }
        return result;
    }

    private static unsafe (Vector3[] vertices, int[] indices) GetMeshData(Model model, IGame game)
    {
        int totalVertices = 0, totalIndices = 0;
        foreach (var meshData in model.Meshes)
        {
            totalVertices += meshData.Draw.VertexBuffers[0].Count;
            totalIndices += meshData.Draw.IndexBuffer.Count;
        }

        var combinedVertices = new Vector3[totalVertices];
        var combinedIndices = new int[totalIndices];
        int vertexOffset = 0, indexOffset = 0;

        foreach (var meshData in model.Meshes)
        {
            var vBuffer = meshData.Draw.VertexBuffers[0].Buffer;
            var iBuffer = meshData.Draw.IndexBuffer.Buffer;
            byte[] verticesBytes = vBuffer.GetData<byte>(game.GraphicsContext.CommandList);
            byte[] indicesBytes = iBuffer.GetData<byte>(game.GraphicsContext.CommandList);

            if ((verticesBytes?.Length ?? 0) == 0 || (indicesBytes?.Length ?? 0) == 0)
            {
                return (combinedVertices[..vertexOffset], combinedIndices[..indexOffset]);
            }

            int vertMappingStart = vertexOffset;

            fixed (byte* bytePtr = verticesBytes)
            {
                var vBindings = meshData.Draw.VertexBuffers[0];
                int count = vBindings.Count;
                int stride = vBindings.Declaration.VertexStride;
                for (int i = 0, vHead = vBindings.Offset; i < count; i++, vHead += stride)
                {
                    combinedVertices[vertexOffset++] = *(Vector3*)(bytePtr + vHead);
                }
            }

            fixed (byte* bytePtr = indicesBytes)
            {
                if (meshData.Draw.IndexBuffer.Is32Bit)
                {
                    foreach (int i in new Span<int>(bytePtr + meshData.Draw.IndexBuffer.Offset, meshData.Draw.IndexBuffer.Count))
                    {
                        combinedIndices[indexOffset++] = vertMappingStart + i;
                    }
                }
                else
                {
                    foreach (ushort i in new Span<ushort>(bytePtr + meshData.Draw.IndexBuffer.Offset, meshData.Draw.IndexBuffer.Count))
                    {
                        combinedIndices[indexOffset++] = vertMappingStart + i;
                    }
                }
            }
        }

        return (combinedVertices, combinedIndices);
    }
}
