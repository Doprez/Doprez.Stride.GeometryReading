using Stride.Core;
using Stride.Core.Diagnostics;
using Stride.Engine;
using Stride.Games;
using Stride.Graphics;
using Stride.Rendering;

namespace Doprez.Stride.GeometryReading.Debug;

/// <summary>
/// An <see cref="EntityProcessor{T}"/> that processes <see cref="GeometryDebugComponent"/> instances.
/// For each component, this processor walks the scene's entities, extracts geometry via the configured
/// readers, and creates synthetic child entities with debug wireframe/solid meshes for visualization.
/// </summary>
/// <remarks>
/// Debug meshes are rebuilt on demand when <see cref="GeometryDebugComponent.IsDirty"/> is <c>true</c>.
/// Synthetic entities are managed (created/destroyed) automatically.
/// </remarks>
public class GeometryDebugProcessor : EntityProcessor<GeometryDebugComponent>
{
    private static readonly Logger Logger = GlobalLogger.GetLogger(nameof(GeometryDebugProcessor));

    private GraphicsDevice _graphicsDevice = null!;
    private Material _wireframeMaterial = null!;
    private Material _solidMaterial = null!;
    private Material _wireframeSeeThroughMaterial = null!;
    private Material _solidSeeThroughMaterial = null!;

    private readonly Dictionary<GeometryDebugComponent, DebugRenderState> _states = new();

    /// <summary>
    /// Creates a new <see cref="GeometryDebugProcessor"/>.
    /// Requires <see cref="TransformComponent"/> on the entity.
    /// </summary>
    public GeometryDebugProcessor()
        : base(typeof(TransformComponent))
    {
    }

    /// <inheritdoc/>
    protected override void OnSystemAdd()
    {
        base.OnSystemAdd();

        var game = Services.GetSafeServiceAs<IGame>();
        _graphicsDevice = game.GraphicsDevice;

        _wireframeMaterial = DebugMaterialHelper.CreateWireframeMaterial(_graphicsDevice);
        _solidMaterial = DebugMaterialHelper.CreateSolidMaterial(_graphicsDevice);

        // See-through variants with disabled depth test
        _wireframeSeeThroughMaterial = DebugMaterialHelper.CreateWireframeMaterial(_graphicsDevice);
        _solidSeeThroughMaterial = DebugMaterialHelper.CreateSolidMaterial(_graphicsDevice);
    }

    /// <inheritdoc/>
    protected override void OnSystemRemove()
    {
        foreach (var (_, state) in _states)
        {
            CleanupState(state);
        }
        _states.Clear();

        base.OnSystemRemove();
    }

    /// <inheritdoc/>
    protected override void OnEntityComponentAdding(Entity entity, GeometryDebugComponent component, GeometryDebugComponent data)
    {
        // Initialize all readers
        foreach (var entry in component.Readers)
        {
            entry.Reader?.Initialize(Services);
        }

        var state = new DebugRenderState();
        _states[component] = state;

        // Force initial build
        component.IsDirty = true;
    }

    /// <inheritdoc/>
    protected override void OnEntityComponentRemoved(Entity entity, GeometryDebugComponent component, GeometryDebugComponent data)
    {
        if (_states.TryGetValue(component, out var state))
        {
            CleanupState(state, entity.Scene);
            _states.Remove(component);
        }
    }

    /// <inheritdoc/>
    public override void Update(GameTime time)
    {
        foreach (var pair in ComponentDatas)
        {
            var component = pair.Key;

            if (!component.Enabled)
                continue;

            if (!component.IsDirty)
                continue;

            if (component.Entity?.Scene == null)
                continue;

            RebuildDebugMeshes(component);
            component.IsDirty = false;
        }
    }

    private void RebuildDebugMeshes(GeometryDebugComponent component)
    {
        var scene = component.Entity.Scene;

        // Clean up old entities
        if (_states.TryGetValue(component, out var state))
        {
            CleanupState(state, scene);
        }
        else
        {
            state = new DebugRenderState();
            _states[component] = state;
        }

        if (component.Readers.Count == 0)
            return;

        // Gather geometry per reader entry
        for (int readerIndex = 0; readerIndex < component.Readers.Count; readerIndex++)
        {
            var entry = component.Readers[readerIndex];
            if (entry.Reader == null)
                continue;

            // Collect geometry from all entities in the scene
            using var combinedData = new GeometryData();

            foreach (var entity in scene.Entities)
            {
                // Skip debug entities we created
                if (entity.Name?.StartsWith("__DebugWireframe_") == true)
                    continue;

                // Skip the entity that holds the debug component itself
                if (entity == component.Entity)
                    continue;

                GatherGeometryRecursive(entry.Reader, entity, combinedData);
            }

            if (combinedData.PointCount == 0 || combinedData.IndexCount == 0)
                continue;

            // Build wireframe mesh
            if (component.ShowWireframe)
            {
                var wireframeMesh = DebugMeshBuilder.BuildWireframeMesh(_graphicsDevice, combinedData, entry.WireframeColor);
                if (wireframeMesh != null)
                {
                    var material = component.SeeThrough ? _wireframeSeeThroughMaterial : _wireframeMaterial;
                    var wireframeEntity = CreateDebugEntity(
                        $"__DebugWireframe_R{readerIndex}_Wire",
                        wireframeMesh,
                        material,
                        component.SeeThrough);

                    scene.Entities.Add(wireframeEntity);
                    state.DebugEntities.Add(wireframeEntity);
                    state.Meshes.Add(wireframeMesh);
                }
            }

            // Build solid mesh
            if (component.ShowSolid)
            {
                var solidMesh = DebugMeshBuilder.BuildSolidMesh(
                    _graphicsDevice, combinedData, entry.SolidColor, entry.SolidOpacity);

                if (solidMesh != null)
                {
                    var material = component.SeeThrough ? _solidSeeThroughMaterial : _solidMaterial;
                    var solidEntity = CreateDebugEntity(
                        $"__DebugWireframe_R{readerIndex}_Solid",
                        solidMesh,
                        material,
                        component.SeeThrough);

                    scene.Entities.Add(solidEntity);
                    state.DebugEntities.Add(solidEntity);
                    state.Meshes.Add(solidMesh);
                }
            }
        }
    }

    private static void GatherGeometryRecursive(GeometryReader reader, Entity entity, GeometryData combined)
    {
        if (reader.TryGetTransformedShapeInfo(entity, out var shapeData))
        {
            using (shapeData)
            {
                combined.AppendOther(shapeData);
            }
        }

        // Recurse into children
        foreach (var child in entity.GetChildren())
        {
            GatherGeometryRecursive(reader, child, combined);
        }
    }

    private static Entity CreateDebugEntity(string name, Mesh mesh, Material material, bool seeThrough)
    {
        var model = new Model
        {
            mesh,
        };
        model.Materials.Add(new MaterialInstance(material));

        var modelComponent = new ModelComponent
        {
            Model = model,
            // Use a high render group so it renders on top when desired
            RenderGroup = seeThrough ? RenderGroup.Group31 : RenderGroup.Group0,
        };

        var entity = new Entity(name)
        {
            modelComponent,
        };

        return entity;
    }

    private static void CleanupState(DebugRenderState state, Scene? scene = null)
    {
        // Remove debug entities from scene
        foreach (var entity in state.DebugEntities)
        {
            scene?.Entities.Remove(entity);
        }
        state.DebugEntities.Clear();

        // Dispose mesh GPU buffers
        foreach (var mesh in state.Meshes)
        {
            if (mesh.Draw?.VertexBuffers != null)
            {
                foreach (var vb in mesh.Draw.VertexBuffers)
                {
                    vb.Buffer?.Dispose();
                }
            }

            mesh.Draw?.IndexBuffer?.Buffer?.Dispose();
        }
        state.Meshes.Clear();
    }

    /// <summary>
    /// Tracks the debug rendering state for a single <see cref="GeometryDebugComponent"/>.
    /// </summary>
    private class DebugRenderState
    {
        /// <summary>Synthetic entities added to the scene for debug rendering.</summary>
        public List<Entity> DebugEntities { get; } = new();

        /// <summary>Mesh objects created for debug rendering (for GPU resource cleanup).</summary>
        public List<Mesh> Meshes { get; } = new();
    }
}
