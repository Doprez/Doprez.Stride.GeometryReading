using Stride.Core;
using Stride.Engine;

namespace Doprez.Stride.GeometryReading;

/// <summary>
/// Abstract base class for geometry readers that extract vertex/index data from entities.
/// Subclasses implement <see cref="TryGetTransformedShapeInfo"/> to read geometry from specific component types
/// (e.g., <see cref="ModelComponent"/>, physics colliders).
/// </summary>
/// <remarks>
/// Call <see cref="Initialize"/> with a valid <see cref="IServiceRegistry"/> before using any reader methods.
/// </remarks>
[DataContract(Inherited = true)]
public abstract class GeometryReader : IGeometryReader
{
    /// <summary>
    /// The service registry used by this reader to resolve engine services (e.g., <c>IGame</c>).
    /// Available after <see cref="Initialize"/> is called.
    /// </summary>
    [DataMemberIgnore]
    protected IServiceRegistry Services = null!;

    /// <summary>
    /// Initializes the reader with the given service registry. Must be called before using the reader.
    /// </summary>
    /// <param name="registry">The Stride service registry providing access to engine services.</param>
    public void Initialize(IServiceRegistry registry)
    {
        Services = registry;
        OnInitialize();
    }

    /// <summary>
    /// Called after the provider has been initialized. Override to perform custom setup.
    /// </summary>
    protected virtual void OnInitialize()
    {
    }

    /// <summary>
    /// Tries to get the shape information for the geometry. The geometry data should be returned with left handed winding and in world space.
    /// </summary>
    /// <param name="entity">The entity to extract geometry from.</param>
    /// <param name="shapeData">The extracted geometry data, or an empty instance on failure.</param>
    /// <returns><c>true</c> if geometry was successfully extracted; otherwise <c>false</c>.</returns>
    public abstract bool TryGetTransformedShapeInfo(Entity entity, out GeometryData shapeData);

    /// <summary>
    /// Tries to get the component that provides the geometry from the entity.
    /// </summary>
    /// <param name="entity">The entity to check for a compatible component.</param>
    /// <param name="component">The component providing geometry, if found.</param>
    /// <returns><c>true</c> if a compatible component was found; otherwise <c>false</c>.</returns>
    public abstract bool TryGetComponent(Entity entity, out EntityComponent component);
}
