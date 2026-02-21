using Stride.Core;
using Stride.Core.Mathematics;

namespace Doprez.Stride.GeometryReading.Debug;

/// <summary>
/// Configuration entry pairing a <see cref="GeometryReader"/> with per-reader display settings
/// such as wireframe color, solid fill color, and opacity.
/// </summary>
[DataContract]
public class DebugReaderEntry
{
    /// <summary>
    /// The geometry reader instance used to extract geometry from scene entities.
    /// This can be any <see cref="GeometryReader"/> subclass (e.g., model, Bepu, Bullet readers).
    /// </summary>
    [DataMember(10)]
    public GeometryReader? Reader { get; set; }

    /// <summary>
    /// The color used for wireframe edges when rendering this reader's geometry.
    /// </summary>
    [DataMember(20)]
    public Color3 WireframeColor { get; set; } = new Color3(0f, 1f, 0f);

    /// <summary>
    /// The color used for solid fill when rendering this reader's geometry in solid mode.
    /// </summary>
    [DataMember(30)]
    public Color3 SolidColor { get; set; } = new Color3(0f, 1f, 0f);

    /// <summary>
    /// The opacity (0–1) of the solid fill. Lower values produce a more translucent fill.
    /// </summary>
    [DataMember(40)]
    public float SolidOpacity { get; set; } = 0.3f;
}
