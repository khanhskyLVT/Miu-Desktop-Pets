using System.Linq;

namespace MiuDesktop;

internal sealed record PetActivity(PetPose Pose, string Name, int[] FrameMilliseconds)
{
    // Row order in the embedded activities sheet.
    public static readonly PetActivity[] All =
    [
        new(PetPose.Skincare, "Dưỡng da", [480, 520, 650, 740, 630]),
        new(PetPose.Selfie, "Chụp selfie", [500, 530, 650, 500, 780]),
        new(PetPose.Coding, "Gõ code", [630, 420, 420, 450, 900]),
        new(PetPose.Tea, "Uống trà", [470, 500, 900, 540, 650]),
        new(PetPose.Eating, "Ăn bánh", [480, 460, 530, 720, 630]),
        new(PetPose.Sleeping, "Ngủ", [620, 740, 1400, 1500, 1300]),
        new(PetPose.Reading, "Đọc sách", [720, 730, 440, 550, 980])
    ];

    public double Duration { get; } = FrameMilliseconds.Sum() / 1000.0;

    public static readonly PetActivity[] RandomChoices = All.Where(activity => activity.Pose != PetPose.Coding).ToArray();
    public static readonly PetActivity[] ReadingOnly = All.Where(activity => activity.Pose == PetPose.Reading).ToArray();
}
