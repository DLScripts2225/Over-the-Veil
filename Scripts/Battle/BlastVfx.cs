using Godot;

namespace OverTheVeil.Battle;

/// <summary>Shell bursts and falling masonry: a flash of fire, a column of thrown earth, then smoke and dust that drift off.</summary>
public partial class BlastVfx() : PuffPool(420, 1918)
{
    private static readonly Color Fire = new(1.0f, 0.42f, 0.10f, 0.95f), Earth = new(0.085f, 0.064f, 0.047f, 0.95f),
        Smoke = new(0.13f, 0.125f, 0.12f, 0.50f), Masonry = new(0.30f, 0.26f, 0.22f, 0.55f);

    /// <summary>A shell bursting in the ground; strength 1 is a field gun's.</summary>
    public void Burst(Vector3 at, float strength)
    {
        for (int i = 0; i < 5; i++)
            Add(at + Around(0.35f) * strength + Vector3.Up * Next(0.2f, 0.9f), Around(1.5f) + Vector3.Up * Next(1f, 4f), Next(0.12f, 0.24f), 0.7f * strength, 2.0f * strength, Fire, glow: 3f);
        for (int i = 0; i < 16; i++)
        {
            float rise = Next(0.35f, 1f);
            Add(at + Around(0.4f) + Vector3.Up * 0.2f, (Around(2.6f * (1.2f - rise * 0.6f)) + Vector3.Up * rise * 11.5f) * MathF.Sqrt(strength),
                Next(0.8f, 1.5f), 0.55f * strength, Next(1.6f, 2.8f) * strength, Earth, fall: 9.5f, drag: 0.7f);
        }
        for (int i = 0; i < 6; i++)
            Add(at + Around(0.9f) + Vector3.Up * Next(0.4f, 2.2f), Around(0.7f) + new Vector3(0.5f, Next(0.7f, 1.8f), 0f), Next(2.0f, 3.6f), 1.4f * strength, Next(3.2f, 4.6f) * strength, Smoke, drag: 0.7f);
    }

    /// <summary>Brick and mortar dust from something that has fallen.</summary>
    public void Dust(Vector3 at, float size)
    {
        for (int i = 0; i < 3; i++)
            Add(at + Around(0.5f), Around(1.4f) + new Vector3(0.4f, Next(0.3f, 1.3f), 0f), Next(1.6f, 3.4f), size * 0.55f, size * Next(1.1f, 1.6f), Masonry, drag: 0.9f);
    }
}
