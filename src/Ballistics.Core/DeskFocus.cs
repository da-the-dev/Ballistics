namespace Ballistics.Core;

/// <summary>What is brought forward at the desk, where the hand book and the calculator don't both fit.</summary>
public enum DeskView
{
    Book,
    Machine,
}

/// <summary>Which of the two the cursor asks for. Heights are parts of the screen's, from the bottom.</summary>
public static class DeskFocus
{
    // While the book is forward, only the top of the machine shows, below this line.
    private const double PeekingEdge = 0.11;

    // The top of the machine when it is forward, with a little to spare.
    private const double MachineTop = 0.5;

    /// <param name="current">What is forward now.</param>
    /// <param name="cursorHeight">How high the cursor is.</param>
    /// <param name="isHeld">True while the mouse button is down, so that a lever dragged upwards changes nothing.</param>
    public static DeskView Next(DeskView current, double cursorHeight, bool isHeld)
    {
        if (isHeld)
        {
            return current;
        }

        // Two lines, so that nothing flickers between them.
        if (current == DeskView.Book)
        {
            return cursorHeight < PeekingEdge ? DeskView.Machine : DeskView.Book;
        }

        return cursorHeight > MachineTop ? DeskView.Book : DeskView.Machine;
    }
}
