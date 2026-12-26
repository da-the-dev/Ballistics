using Balistics.Core;
using Il2Cpp;
using UnityEngine;

namespace Balistics.Mod;

/// <summary>
/// The paper firing table. It shows the page for the shell and charge set on the desk's dials, so it needs no
/// controls of its own and leaves the mouse to the game.
/// </summary>
internal sealed class FiringTableWindow
{
    private const float Left = 20;
    private const float Top = 20;
    private const float RowHeight = 18;
    private static readonly float[] ColumnWidths = [40, 60, 60, 80, 70];

    private IReadOnlyList<FiringTableRow> _rows = [];
    private (string Shell, int Charge) _page;
    private float _nextRead;
    private bool _isOpen;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            _isOpen = value;
            _nextRead = 0;
        }
    }

    /// <summary>Call from OnGUI.</summary>
    public void Draw()
    {
        ReadDials();

        bool withWind = GameState.Mode == BallisticsMode.Full;
        int columns = withWind ? ColumnWidths.Length : 3;
        float width = ColumnWidths.Take(columns).Sum() + 24;
        float height = ((_rows.Count + 4) * RowHeight) + 16;
        // Twice, because the default box is mostly transparent.
        GUI.Box(new Rect(Left, Top, width, height), "");
        GUI.Box(new Rect(Left, Top, width, height), "");

        float y = Top + 8;
        Line(y, width, $"FIRING TABLE  {_page.Shell}  charge {_page.Charge}");
        y += RowHeight;
        if (GameState.Mode == BallisticsMode.Standard)
        {
            Line(y, width, "Standard: elev = 12 x km / charge");
            return;
        }

        Conditions weather = GameState.Conditions;
        Line(y, width, weather.IsCalm ? "Calm air" : $"Wind {weather.WindMetresPerSecond:0} m/s from {weather.WindFromDegrees:0}");
        y += RowHeight;
        Row(y, columns, ["km", "elev", "time s", "head 10", "cross 10"]);
        foreach (FiringTableRow row in _rows)
        {
            y += RowHeight;
            Row(y, columns,
            [
                $"{row.RangeKilometres:0}",
                $"{row.ElevationDegrees:0.00}",
                $"{row.TimeSeconds:0.0}",
                $"{-row.HeadwindMetres:0} m",
                $"{row.CrosswindDegrees:0.00}",
            ]);
        }
    }

    private static void Line(float y, float width, string text)
    {
        GUI.Label(new Rect(Left + 12, y, width, RowHeight + 4), text);
    }

    private static void Row(float y, int columns, string[] cells)
    {
        float x = Left + 12;
        for (int column = 0; column < columns; column++)
        {
            GUI.Label(new Rect(x, y, ColumnWidths[column], RowHeight + 4), cells[column]);
            x += ColumnWidths[column];
        }
    }

    // OnGUI runs several times a frame, so look at the desk only a few times a second.
    private void ReadDials()
    {
        if (Time.unscaledTime < _nextRead)
        {
            return;
        }

        _nextRead = Time.unscaledTime + 0.25f;

        ArtilleryComputer computer = UnityEngine.Object.FindFirstObjectByType<ArtilleryComputer>();
        ShellDefinition? definition =
            ComputerPatch.DialledShell(UnityEngine.Object.FindFirstObjectByType<FireMissionCardPrinter>());
        if (definition == null && computer != null && computer.shellBlueprint != null)
        {
            definition = computer.shellBlueprint.shellDefinition;
        }

        int charge = 1;
        if (computer != null && computer.powderChargeDial != null)
        {
            charge = Mathf.Clamp(
                Mathf.RoundToInt(computer.powderChargeDial.accumulatedValue), 1, PowderCharge.Highest);
        }

        // In the main menu there is no desk, so show the reference page.
        Shell shell = ShellCatalog.Reference;
        ChargeSpec spec = PowderCharge.Spec(charge);
        if (definition != null && GameState.TryReadShell(definition, charge, out Shell dialled, out ChargeSpec read))
        {
            shell = dialled;
            spec = read;
        }

        _page = (shell.Id, charge);
        _rows = GameState.Mode == BallisticsMode.Standard
            ? []
            : FiringTable.Build(GameState.Solver, shell, spec);
    }
}
