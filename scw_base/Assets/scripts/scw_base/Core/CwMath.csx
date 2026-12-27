public static class CwMath
{
    public const float UnitsPerMetre = 39.37f;

    /// <summary>Tangent of half the camera's horizontal view: how far the edge of the screen is to the side, one unit ahead.</summary>
    public static float HalfWidth( CameraComponent camera )
    {
        float half = MathF.Tan( camera.FieldOfView.DegreeToRadian() * 0.5f );
        return camera.FovAxis == CameraComponent.Axis.Vertical ? half * Screen.Width / Screen.Height : half;
    }
}
