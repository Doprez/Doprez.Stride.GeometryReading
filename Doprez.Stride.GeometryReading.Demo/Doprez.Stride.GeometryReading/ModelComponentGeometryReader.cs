using Stride.Core;
using Stride.Core.Diagnostics;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Games;
using Stride.Rendering;

namespace Doprez.Stride.GeometryReading;

/// <summary>
/// Reads geometry data from a <see cref="ModelComponent"/> on an entity.
/// This reader is always available in a Stride project since <see cref="ModelComponent"/> is part of the core engine.
/// </summary>
public class ModelComponentGeometryReader : GeometryReader
{
    private readonly Logger _logger = GlobalLogger.GetLogger(nameof(ModelComponentGeometryReader));

    public override bool TryGetComponent(Entity entity, out EntityComponent component)
    {
        component = entity.Get<ModelComponent>();
        return component != null;
    }

    public override bool TryGetTransformedShapeInfo(Entity entity, out GeometryData shapeData)
    {
        var modelComponent = entity.Get<ModelComponent>();

        if (modelComponent == null)
        {
            _logger.Info($"Entity {entity.Name} does not have a {nameof(ModelComponent)}.");
            shapeData = new();
            return false;
        }

        var model = modelComponent.Model;
        if (model == null)
        {
            _logger.Warning($"Entity {entity.Name} has a {nameof(ModelComponent)} but its Model is null.");
            shapeData = new();
            return false;
        }

        var (vertices, indices) = GetMeshData(model, Services.GetSafeServiceAs<IGame>());

        if (vertices.Length == 0 || indices.Length == 0)
        {
            _logger.Error($"Model data for entity {entity.Name} was invalid and returned empty arrays.");
            shapeData = new();
            return false;
        }

        shapeData = new GeometryData();
        shapeData.AppendArrays(vertices, indices, entity.Transform.WorldMatrix);

        return true;
    }

    private static unsafe (Vector3[] vertices, int[] indices) GetMeshData(Model model, IGame game)
    {
        int totalVertices = 0, totalIndices = 0;
        foreach (var meshData in model.Meshes)
        {
            totalVertices += meshData.Draw.VertexBuffers[0].Count;
            totalIndices += meshData.Draw.IndexBuffer.Count;
        }

        var combinedVertices = new List<Vector3>(totalVertices);
        var combinedIndices = new List<int>(totalIndices);

        foreach (var meshData in model.Meshes)
        {
            var vBuffer = meshData.Draw.VertexBuffers[0].Buffer;
            var iBuffer = meshData.Draw.IndexBuffer.Buffer;
            byte[] verticesBytes = vBuffer.GetData<byte>(game.GraphicsContext.CommandList);
            byte[] indicesBytes = iBuffer.GetData<byte>(game.GraphicsContext.CommandList);

            if ((verticesBytes?.Length ?? 0) == 0 || (indicesBytes?.Length ?? 0) == 0)
            {
                return (combinedVertices.ToArray(), combinedIndices.ToArray());
            }

            int vertMappingStart = combinedVertices.Count;

            fixed (byte* bytePtr = verticesBytes)
            {
                var vBindings = meshData.Draw.VertexBuffers[0];
                int count = vBindings.Count;
                int stride = vBindings.Declaration.VertexStride;
                for (int i = 0, vHead = vBindings.Offset; i < count; i++, vHead += stride)
                {
                    var pos = *(Vector3*)(bytePtr + vHead);
                    combinedVertices.Add(pos);
                }
            }

            fixed (byte* bytePtr = indicesBytes)
            {
                if (meshData.Draw.IndexBuffer.Is32Bit)
                {
                    foreach (int i in new Span<int>(bytePtr + meshData.Draw.IndexBuffer.Offset, meshData.Draw.IndexBuffer.Count))
                    {
                        combinedIndices.Add(vertMappingStart + i);
                    }
                }
                else
                {
                    foreach (ushort i in new Span<ushort>(bytePtr + meshData.Draw.IndexBuffer.Offset, meshData.Draw.IndexBuffer.Count))
                    {
                        combinedIndices.Add(vertMappingStart + i);
                    }
                }
            }
        }

        return (combinedVertices.ToArray(), combinedIndices.ToArray());
    }
}
