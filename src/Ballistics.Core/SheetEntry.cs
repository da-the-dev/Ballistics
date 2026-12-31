using System.Globalization;

namespace Ballistics.Core;

/// <summary>A line of the worksheet the player can type on.</summary>
public enum SheetField
{
    None,
    Head,
    Range,
    Cross,
    Bearing,
}

/// <summary>What is being typed on the worksheet, until Enter or a click elsewhere writes it down.</summary>
public sealed class SheetEntry
{
    // Room for 296.9 and a spare.
    private const int LongestEntry = 6;

    public SheetField Field { get; private set; }

    public string Text { get; private set; } = "";

    public void Start(SheetField field)
    {
        Field = field;
        Text = "";
    }

    /// <summary>Takes a digit or a decimal point. Anything else is ignored.</summary>
    public void Type(char letter)
    {
        if (Field == SheetField.None || Text.Length >= LongestEntry)
        {
            return;
        }

        bool isPoint = letter is '.' or ',';
        if (isPoint && !Text.Contains('.'))
        {
            Text += '.';
        }
        else if (letter is >= '0' and <= '9')
        {
            Text += letter;
        }
    }

    public void Backspace()
    {
        if (Text.Length > 0)
        {
            Text = Text[..^1];
        }
    }

    /// <summary>Writes the number on the card and stops typing. Nothing typed leaves the line as it was.</summary>
    public void Commit(HandCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (double.TryParse(Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number))
        {
            card.Write(Field, number);
        }

        Cancel();
    }

    public void Cancel()
    {
        Field = SheetField.None;
        Text = "";
    }
}
