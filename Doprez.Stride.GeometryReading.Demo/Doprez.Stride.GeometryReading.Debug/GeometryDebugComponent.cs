using Stride.Core;
using Stride.Engine;
using Stride.Engine.Design;

namespace Doprez.Stride.GeometryReading.Debug;

/// <summary>
/// An entity component that configures debug visualization of geometry reader data.
/// Attach this to any entity in a scene to enable wireframe/solid debug rendering of all
/// geometry discovered by the configured <see cref="DebugReaderEntry"/> readers.
/// </summary>
/// <remarks>
/// Each reader entry can have its own wireframe/solid color. Use <see cref="MarkDirty"/> to
/// trigger a rebuild of the debug meshes after the scene changes.
/// </remarks>
[DataContract("GeometryDebugComponent")]
[DefaultEntityComponentProcessor(typeof(GeometryDebugProcessor), ExecutionMode = ExecutionMode.Runtime)]
[ComponentCategory("Debug")]
public class GeometryDebugComponent : EntityComponent
{
    private bool _isDirty = true;
    private bool _showWireframe = true;
    private bool _showSolid;
    private bool _seeThrough = true;
    private bool _enabled = true;

    /// <summary>
    /// The list of geometry reader entries. Each entry pairs a <see cref="GeometryReader"/>
    /// with per-reader color and opacity settings.
    /// </summary>
    [DataMember(10)]
    public List<DebugReaderEntry> Readers { get; set; } = new();

    /// <summary>
    /// Whether to render wireframe edges for the debug geometry.
    /// </summary>
    [DataMember(20)]
    public bool ShowWireframe
    {
        get => _showWireframe;
        set
        {
            if (_showWireframe != value)
            {
                _showWireframe = value;
                _isDirty = true;
            }
        }
    }

    /// <summary>
    /// Whether to render a translucent solid fill (with wireframe edges on top) for the debug geometry.
    /// </summary>
    [DataMember(30)]
    public bool ShowSolid
    {
        get => _showSolid;
        set
        {
            if (_showSolid != value)
            {
                _showSolid = value;
                _isDirty = true;
            }
        }
    }

    /// <summary>
    /// When <c>true</c>, the debug wireframe/solid is rendered with depth testing disabled,
    /// making it visible through other scene geometry.
    /// </summary>
    [DataMember(40)]
    public bool SeeThrough
    {
        get => _seeThrough;
        set
        {
            if (_seeThrough != value)
            {
                _seeThrough = value;
                _isDirty = true;
            }
        }
    }

    /// <summary>
    /// Master toggle to enable or disable the entire debug visualization.
    /// </summary>
    [DataMember(50)]
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled != value)
            {
                _enabled = value;
                _isDirty = true;
            }
        }
    }

    /// <summary>
    /// Whether the debug visualization needs to be rebuilt. Automatically set when properties change.
    /// </summary>
    [DataMemberIgnore]
    public bool IsDirty
    {
        get => _isDirty;
        internal set => _isDirty = value;
    }

    /// <summary>
    /// Marks the debug visualization as dirty so it will be rebuilt on the next processor update.
    /// Call this after scene entities change (added/removed/transformed).
    /// </summary>
    public void MarkDirty()
    {
        _isDirty = true;
    }
}
