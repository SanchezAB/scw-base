/// <summary>
/// The local player's weight and toggle sprint. One for all guns, so switching never takes the weight off an already
/// slowed speed and a sprint goes on.
/// </summary>
public sealed class CwMovement
{
    private float _baseRun;
    private float _setRun = -1f;
    private float _baseWalk;
    private float _setWalk = -1f;

    private PlayerController _sprinter;
    /// <summary>The game's own RunByDefault, put back when SCW lets go.</summary>
    private bool _runByDefault;
    private bool _sprinting;
    private float _lastSprintUpdate;

    // CW 2.0: never below 80, and a speed already below that stays
    private static float Slowed( float speed, float dec ) => MathF.Max( speed - dec, MathF.Min( speed, 80f ) );

    // shortcut: a gamemode that assigns the speeds after this each frame wins that frame, give it a hook here if one has to
    public void ApplyWeight( PlayerController c, float speedDec, bool aiming )
    {
        // Anything else that set a speed (a role, a new player) is the new base
        if ( c.RunSpeed != _setRun ) _baseRun = c.RunSpeed;
        if ( c.WalkSpeed != _setWalk ) _baseWalk = c.WalkSpeed;
        c.RunSpeed = _setRun = Slowed( _baseRun, speedDec );
        // Walking is only slowed while aiming, as in CW 2.0
        c.WalkSpeed = _setWalk = aiming ? Slowed( _baseWalk, speedDec ) : MathF.Min( _baseWalk, _setRun );
    }

    // The controller runs when RunByDefault and its run button differ, in every gamemode, so the button itself stays free for the game
    public void ApplySprint( PlayerController c )
    {
        if ( !CwPreferences.TogglesSprint() )
        {
            RestoreSprint();
            return;
        }

        if ( _sprinter != c )
        {
            RestoreSprint();
            _sprinter = c;
            _runByDefault = c.RunByDefault;
        }
        // Survives switching guns, but not a while without one
        if ( Time.Now - _lastSprintUpdate > 0.25f ) _sprinting = false;
        _lastSprintUpdate = Time.Now;

        bool held = Input.Down( c.AltMoveButton );
        // Holding run keeps it on while standing, so it can be pressed before moving
        if ( Input.Pressed( c.AltMoveButton ) ) _sprinting = !_sprinting;
        if ( !held && Input.AnalogMove.IsNearZeroLength ) _sprinting = false;
        c.RunByDefault = (_runByDefault != _sprinting) != held;
    }

    /// <summary>Gives the speeds and the run button back to the game.</summary>
    public void Restore( PlayerController c )
    {
        RestoreSprint();
        if ( c == null ) return;
        if ( c.RunSpeed == _setRun ) c.RunSpeed = _baseRun;
        if ( c.WalkSpeed == _setWalk ) c.WalkSpeed = _baseWalk;
        _setRun = _setWalk = -1f;
    }

    private void RestoreSprint()
    {
        if ( _sprinter.IsValid() ) _sprinter.RunByDefault = _runByDefault;
        _sprinter = null;
    }
}
