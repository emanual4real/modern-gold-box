namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampOptions
{
    public Difficulty Difficulty { get; private set; } = Difficulty.Novice;
    public byte GameDelay { get; private set; } = 4;
    public bool PicturesEnabled { get; private set; } = true;
    public bool AnimationsEnabled { get; private set; } = true;

    public void SetDifficulty(Difficulty difficulty)
    {
        if (!Enum.IsDefined(difficulty))
        {
            throw new ArgumentOutOfRangeException(nameof(difficulty));
        }

        Difficulty = difficulty;
    }

    public void SetGameDelay(byte value)
    {
        if (value > 9)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Game delay must be between 0 and 9.");
        }
        GameDelay = value;
    }

    public void SpeedUp()
    {
        if (GameDelay > 0)
        {
            GameDelay--;
        }
    }

    public void SlowDown()
    {
        if (GameDelay < 9)
        {
            GameDelay++;
        }
    }

    public bool TogglePictures()
    {
        PicturesEnabled = !PicturesEnabled;
        return PicturesEnabled;
    }

    public bool ToggleAnimations()
    {
        AnimationsEnabled = !AnimationsEnabled;
        return AnimationsEnabled;
    }
}
