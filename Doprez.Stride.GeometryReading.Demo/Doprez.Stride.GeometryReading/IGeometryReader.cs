using Stride.Engine;

namespace Doprez.Stride.GeometryReading;

/// <summary>
/// Interface for reading geometry data from entities.
/// Implementations extract vertex positions and triangle indices from different entity component types
/// (e.g., <see cref="ModelComponent"/>, physics colliders).
/// </summary>
public interface IGeometryReader
{
    /// <summary>
    /// Tries to get the geometry for the given entity, transformed into world space with left-handed winding order.
    /// </summary>
    /// <param name="entity">The entity to extract geometry from.</param>
    /// <param name="shapeData">
    /// When this method returns <c>true</c>, contains the extracted geometry data in world space.
    /// When this method returns <c>false</c>, contains an empty <see cref="GeometryData"/>.
    /// The caller is responsible for calling <see cref="GeometryData.Dispose"/> when done.
    /// </param>
    /// <returns><c>true</c> if geometry was successfully extracted; otherwise <c>false</c>.</returns>
    bool TryGetTransformedShapeInfo(Entity entity, out GeometryData shapeData);

    /// <summary>
    /// Tries to get the component that provides geometry data from the given entity.
    /// </summary>
    /// <param name="entity">The entity to check for a compatible component.</param>
    /// <param name="component">
    /// When this method returns <c>true</c>, contains the component that provides geometry.
    /// </param>
    /// <returns><c>true</c> if a compatible component was found; otherwise <c>false</c>.</returns>
    bool TryGetComponent(Entity entity, out EntityComponent component);
}
