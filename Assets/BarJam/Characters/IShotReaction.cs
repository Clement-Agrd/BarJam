namespace BarJam
{
    /// <summary>Implemented by anything that wants to react when its BarTarget is shot (a customer getting angry, for example).</summary>
    public interface IShotReaction
    {
        void OnShot();
    }
}
