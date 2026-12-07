namespace Planetarium.Core.Domain;

/// <summary>How worlds are used on an instance. Shown in the UI as the System's mode.</summary>
public enum InstanceMode
{
    /// <summary>One world that auto-launches when the instance starts.</summary>
    Dedicated,

    /// <summary>Several worlds take turns being the active world (UI term: Orbit).</summary>
    Rotating
}
