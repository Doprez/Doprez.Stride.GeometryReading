using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace Doprez.Stride.GeometryReading.Debug;

/// <summary>
/// Helper class for creating materials used by the debug wireframe/solid rendering.
/// Materials use vertex color as emissive output (unlit), with optional alpha blending for solid mode.
/// </summary>
public static class DebugMaterialHelper
{
    /// <summary>
    /// Creates an unlit, opaque material that reads color from vertex data.
    /// Suitable for wireframe line rendering.
    /// </summary>
    /// <param name="graphicsDevice">The graphics device to create the material on.</param>
    /// <returns>An opaque vertex-colored material.</returns>
    public static Material CreateWireframeMaterial(GraphicsDevice graphicsDevice)
    {
        var descriptor = new MaterialDescriptor
        {
            Attributes =
            {
                Emissive = new MaterialEmissiveMapFeature(new ComputeVertexStreamColor())
                {
                    Intensity = new ComputeFloat(1.0f),
                },
                // No diffuse, specular, etc. — purely emissive/unlit
            },
        };

        return Material.New(graphicsDevice, descriptor);
    }

    /// <summary>
    /// Creates an unlit, alpha-blended material that reads color (including alpha) from vertex data.
    /// Suitable for translucent solid fill rendering.
    /// </summary>
    /// <param name="graphicsDevice">The graphics device to create the material on.</param>
    /// <returns>A translucent vertex-colored material.</returns>
    public static Material CreateSolidMaterial(GraphicsDevice graphicsDevice)
    {
        var descriptor = new MaterialDescriptor
        {
            Attributes =
            {
                Emissive = new MaterialEmissiveMapFeature(new ComputeVertexStreamColor())
                {
                    Intensity = new ComputeFloat(1.0f),
                },
                Transparency = new MaterialTransparencyBlendFeature(),
            },
        };

        return Material.New(graphicsDevice, descriptor);
    }
}
