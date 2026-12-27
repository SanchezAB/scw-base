using System;

/// <summary>
/// Stops a cheater from flooding everyone with one kind of message. Every machine keeps its own count for each gun, and lets far more
/// through than an honest player sends.
/// </summary>
public sealed class CwRateLimit
{
    private float _left = float.MaxValue;
    private float _at;

    /// <param name="perSecond">How many are let through for as long as they keep coming.</param>
    /// <param name="atOnce">How many may arrive together, as they do after a hitch.</param>
    public bool Allows( float perSecond, float atOnce )
    {
        // Time restarts with each session
        _left = MathF.Min( atOnce, _left + MathF.Max( 0f, Time.Now - _at ) * perSecond );
        _at = Time.Now;
        if ( _left < 1f ) return false;
        _left -= 1f;
        return true;
    }
}
