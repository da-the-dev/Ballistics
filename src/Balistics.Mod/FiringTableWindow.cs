using Balistics.Core;
using Il2Cpp;
using Il2CppInterop.Runtime;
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
    private const float SmallestWidth = 280;
    private const float ScreenHeightAtNormalSize = 1080;
    private static readonly float[] ColumnWidths = [40, 60, 60, 80, 70];

    private IReadOnlyList<FiringTableRow> _rows = [];
    private (string Shell, int Charge) _page;
    private (Shell, ChargeSpec, BallisticsMode, bool) _built;
    private float _nextRead;
    private bool _isOpen;
    private Font? _font;
    private GUIStyle? _style;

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
        if (!PrepareStyle())
        {
            return;
        }

        bool withWind = GameState.Mode == BallisticsMode.Full;
        int columns = withWind ? ColumnWidths.Length : 3;
        float width = Math.Max(SmallestWidth, ColumnWidths.Take(columns).Sum() + 24);
        // Grow with the screen, so the text stays readable on a high-resolution one.
        Matrix4x4 previousMatrix = GUI.matrix;
        float scale = Math.Max(1, Screen.height / ScreenHeightAtNormalSize);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float height = ((_rows.Count + 4) * RowHeight) + 16;
        Color previousColor = GUI.color;
        GUI.color = new Color(0.09f, 0.10f, 0.11f, 0.95f);
        GUI.DrawTexture(new Rect(Left, Top, width, height), Texture2D.whiteTexture);
        GUI.color = previousColor;

        DrawPage(width, columns);
        GUI.matrix = previousMatrix;
    }

    private void DrawPage(float width, int columns)
    {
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

    private void Line(float y, float width, string text)
    {
        GUI.Label(new Rect(Left + 12, y, width, RowHeight + 4), text, _style!);
    }

    private void Row(float y, int columns, string[] cells)
    {
        float x = Left + 12;
        for (int column = 0; column < columns; column++)
        {
            GUI.Label(new Rect(x, y, ColumnWidths[column], RowHeight + 4), cells[column], _style!);
            x += ColumnWidths[column];
        }
    }

    // Unity's default font has no data in this game, so text drawn with it is invisible. The game's own fonts work.
    private bool PrepareStyle()
    {
        // A scene change can unload the font, and then it is null again.
        if (_font == null)
        {
            foreach (UnityEngine.Object item in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Font>()))
            {
                Font font = item.Cast<Font>();
                if (font.name == "LegacyRuntime")
                {
                    continue;
                }

                _font = font;
                if (font.name == "LiberationSans")
                {
                    break;
                }
            }
        }

        if (_font == null)
        {
            return false;
        }

        if (_style == null)
        {
            _style = new GUIStyle { fontSize = 15 };
            _style.normal.textColor = new Color(0.92f, 0.91f, 0.88f, 1);
        }

        _style.font = _font;
        return true;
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

        // Building a page takes long enough to drop frames, so only do it when the page changes.
        (Shell, ChargeSpec, BallisticsMode, bool) wanted = (shell, spec, GameState.Mode, GameState.Solver.RealFlightTime);
        if (wanted == _built)
        {
            return;
        }

        _built = wanted;
        _rows = GameState.Mode == BallisticsMode.Standard
            ? []
            : FiringTable.Build(GameState.Solver, shell, spec);
    }
}
