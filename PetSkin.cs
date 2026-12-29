using System;

namespace MiuDesktop;

internal sealed record PetSkin(string Name, string MotionResource, int MotionRows, string ActivityResource,
    int Density = 1, Guid? ImportedId = null, bool Generated2D = false)
{
    public const string GeminiName = "Gemini Chan";

    public static readonly PetSkin Miu =
        new("Miu tóc xanh tím", "Miu.Spritesheet.png", 11, "Miu.Activities.png");

    public static readonly PetSkin Gemini =
        new(GeminiName, "Miu.Gemini.Motion.png", 5, "Miu.Gemini.Activities.png", 2);

    public static readonly PetSkin Scholar =
        new("GPT Chan · Pháp sư", "Miu.Scholar.Motion.png", 5, "Miu.Scholar.Activities.png", 2);

    public static readonly PetSkin DeepSeek =
        new("DeepSeek Chan", "Miu.DeepSeek.Motion.png", 5, "Miu.DeepSeek.Activities.png", 2);

    public static readonly PetSkin Gemma =
        new("Gemma Chan · Tech", "Miu.Gemma.Motion.png", 5, "Miu.Gemma.Activities.png", 2);

    public bool UsesScholarTimeline => this == Scholar || this == DeepSeek || this == Gemma;
    public bool UsesGeminiBehavior => this == Gemini || UsesScholarTimeline;
    internal string CubismId => this == Scholar ? "Scholar" : this == Gemini ? "Gemini" :
        this == DeepSeek ? "DeepSeek" : this == Gemma ? "Gemma" : throw new InvalidOperationException("Skin has no Cubism rig.");
    public bool HasTailRibbon => this == Gemini || this == Gemma;
    public bool HasWalk => UsesGeminiBehavior;
    internal double SeatHeight => .70;
    public bool Supports(PetActivity activity) => !Generated2D || activity.Pose == PetPose.Reading;

    public static readonly PetSkin[] All = [Miu, Gemini, Scholar, DeepSeek, Gemma];
}
