namespace Ballistics.Core;

/// <summary>
/// A crank calculator of the period. The levers set a number, and each turn of the crank adds it to the result at the
/// carriage's place. Turning backwards takes it away. Like the real machine, it wraps around at both ends.
/// </summary>
public sealed class CrankMachine
{
    public const int LeverCount = 6;
    public const int ResultDigits = 8;
    public const int TurnDigits = 4;
    public const int CarriagePlaces = 4;

    /// <summary>The result has four decimals: the two you read, and two more where hundredths build up.</summary>
    public const int DecimalPlaces = 4;

    private readonly int[] _levers = new int[LeverCount];

    public long Result { get; private set; }

    /// <summary>How often the crank was turned at each carriage place, which reads as the multiplier.</summary>
    public long Turns { get; private set; }

    /// <summary>0 adds the levers as they are, 1 adds ten times as much, and so on.</summary>
    public int Carriage { get; private set; }

    /// <summary>The result as a number with its decimals.</summary>
    public double Reading => Result / (double)PowerOfTen(DecimalPlaces);

    /// <summary>The number set on the levers.</summary>
    public long Setting
    {
        get
        {
            long setting = 0;
            for (int index = 0; index < LeverCount; index++)
            {
                setting += _levers[index] * PowerOfTen(index);
            }

            return setting;
        }
    }

    /// <param name="index">0 is the units lever, on the right.</param>
    public int Lever(int index) => _levers[index];

    public void SetLever(int index, int digit) => _levers[index] = Math.Clamp(digit, 0, 9);

    /// <param name="direction">1 turns forwards and adds, -1 turns backwards and subtracts.</param>
    public void Crank(int direction)
    {
        long step = Math.Sign(direction) * PowerOfTen(Carriage);
        Result = Wrap(Result + (Setting * step), PowerOfTen(ResultDigits));
        Turns = Wrap(Turns + step, PowerOfTen(TurnDigits));
    }

    public void ShiftCarriage(int places) => Carriage = (int)Wrap(Carriage + places, CarriagePlaces);

    /// <summary>Puts the carriage at a place, stopping at the ends of its travel.</summary>
    public void MoveCarriageTo(int place) => Carriage = Math.Clamp(place, 0, CarriagePlaces - 1);

    public void ClearResult() => Result = 0;

    public void ClearTurns() => Turns = 0;

    /// <summary>The digit of a number at a place, 0 being the units.</summary>
    public static int Digit(long number, int place) => (int)(number / PowerOfTen(place) % 10);

    private static long Wrap(long number, long modulus) => ((number % modulus) + modulus) % modulus;

    private static long PowerOfTen(int exponent)
    {
        long power = 1;
        for (int step = 0; step < exponent; step++)
        {
            power *= 10;
        }

        return power;
    }
}
