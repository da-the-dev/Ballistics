using System.Globalization;

namespace Ballistics.Core;

/// <summary>A box of the worksheet the player can type in.</summary>
public enum SheetField
{
    None,
    Head,
    Range,
    Cross,
    Bearing,
    Elevation,
}

/// <summary>The shape of a box: how many figures go before its printed point, and how many after.</summary>
public readonly record struct BoxShape(int Whole, int Decimals)
{
    public int Cells => Whole + Decimals;

    public static BoxShape Of(SheetField field)
    {
        return field switch
        {
            SheetField.Head => new BoxShape(3, 0),
            SheetField.Cross => new BoxShape(1, 2),
            SheetField.Bearing => new BoxShape(3, 1),
            _ => new BoxShape(2, 2),
        };
    }

    /// <summary>A written number as it sits in the box, a space for each empty cell.</summary>
    public string Fill(double? value)
    {
        if (value == null)
        {
            return new string(' ', Cells);
        }

        string figures = Math.Abs(value.Value).ToString("F" + Decimals, CultureInfo.InvariantCulture)
            .Replace(".", "", StringComparison.Ordinal);
        return figures.PadLeft(Cells);
    }
}

/// <summary>
/// What is being typed in a box, until Enter or a click elsewhere writes it down. Figures fill the box from the right,
/// as on a till, so the point can't land in the wrong place. Typing the point works too.
/// </summary>
public sealed class SheetEntry
{
    public SheetField Field { get; private set; }

    public string Text { get; private set; } = "";

    /// <summary>The box as it looks now, a space for each empty cell.</summary>
    public string Cells
    {
        get
        {
            BoxShape shape = BoxShape.Of(Field);
            int point = Text.IndexOf('.', StringComparison.Ordinal);
            if (point < 0)
            {
                return Text.PadLeft(shape.Cells);
            }

            return Text[..point].PadLeft(shape.Whole) + Text[(point + 1)..].PadRight(shape.Decimals);
        }
    }

    public void Start(SheetField field)
    {
        Field = field;
        Text = "";
    }

    /// <summary>Takes a figure or a decimal point. Whatever the box has no room for is ignored.</summary>
    public void Type(char letter)
    {
        if (Field == SheetField.None)
        {
            return;
        }

        BoxShape shape = BoxShape.Of(Field);
        int point = Text.IndexOf('.', StringComparison.Ordinal);
        if (letter is '.' or ',')
        {
            if (point < 0 && shape.Decimals > 0 && Text.Length <= shape.Whole)
            {
                Text += '.';
            }

            return;
        }

        if (letter is < '0' or > '9')
        {
            return;
        }

        bool isFull = point < 0 ? Text.Length >= shape.Cells : Text.Length - point - 1 >= shape.Decimals;
        if (!isFull)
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

    /// <summary>Writes the number on the card and stops typing. Nothing typed leaves the box as it was.</summary>
    /// <returns>The box that was written, or None.</returns>
    public SheetField Commit(HandCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        SheetField written = SheetField.None;
        if (double.TryParse(Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number))
        {
            // Without a point, the last figures are the ones after it.
            if (!Text.Contains('.', StringComparison.Ordinal))
            {
                number /= Math.Pow(10, BoxShape.Of(Field).Decimals);
            }

            card.Write(Field, number);
            written = Field;
        }

        Cancel();
        return written;
    }

    public void Cancel()
    {
        Field = SheetField.None;
        Text = "";
    }
}
