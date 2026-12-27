namespace Ballistics.Core;

/// <summary>
/// Follows one shell through the air until it comes down again: gravity, drag against the moving air, and the
/// Coriolis effect. Axes are east, north and up, in metres.
/// </summary>
internal static class Trajectory
{
    private const double Gravity = 9.81;
    private const double SeaLevelAirDensity = 1.225;
    private const double AirScaleHeightMetres = 8500;
    private const double EarthRadiansPerSecond = 7.292e-5;
    private const double LongestFlightSeconds = 600;

    /// <summary>Where a shell lands, in metres from the gun.</summary>
    internal readonly record struct Landing(double East, double North, double Seconds);

    private readonly record struct State(Vector Position, Vector Velocity);

    private readonly record struct Vector(double East, double North, double Up)
    {
        public static Vector operator +(Vector a, Vector b) => new(a.East + b.East, a.North + b.North, a.Up + b.Up);

        public static Vector operator -(Vector a, Vector b) => new(a.East - b.East, a.North - b.North, a.Up - b.Up);

        public static Vector operator *(Vector a, double scale) => new(a.East * scale, a.North * scale, a.Up * scale);

        public double Length => Math.Sqrt((East * East) + (North * North) + (Up * Up));
    }

    public static Landing Simulate(
        Shell shell,
        double muzzleSpeed,
        double elevationDegrees,
        double bearingDegrees,
        Conditions conditions,
        double stepSeconds)
    {
        if (elevationDegrees <= 0 || muzzleSpeed <= 0)
        {
            return new Landing(0, 0, 0);
        }

        double area = Math.PI * shell.CalibreMetres * shell.CalibreMetres / 4;
        double drag = 0.5 * SeaLevelAirDensity * shell.DragCoefficient * area / shell.MassKilograms;

        double elevation = Radians(elevationDegrees);
        double bearing = Radians(bearingDegrees);
        double flat = muzzleSpeed * Math.Cos(elevation);
        State state = new(
            new Vector(0, 0, 0),
            new Vector(flat * Math.Sin(bearing), flat * Math.Cos(bearing), muzzleSpeed * Math.Sin(elevation)));

        // Wind is named by where it comes from, so the air moves the opposite way.
        double windFrom = Radians(conditions.WindFromDegrees);
        Vector wind = new Vector(Math.Sin(windFrom), Math.Cos(windFrom), 0) * -conditions.WindMetresPerSecond;

        Vector spin = new(0, 0, 0);
        if (conditions.EarthRotation)
        {
            double latitude = Radians(conditions.LatitudeDegrees);
            spin = new Vector(0, Math.Cos(latitude), Math.Sin(latitude)) * EarthRadiansPerSecond;
        }

        // A nearly flat shot is over in a moment, so give it at least twenty steps.
        double flatFlightSeconds = 2 * state.Velocity.Up / Gravity;
        stepSeconds = Math.Min(stepSeconds, flatFlightSeconds / 20);

        double seconds = 0;
        while (seconds < LongestFlightSeconds)
        {
            State next = Step(state, drag, wind, spin, stepSeconds);
            if (next.Position.Up <= 0)
            {
                // Cut the last step where the shell reaches the ground.
                double share = state.Position.Up / (state.Position.Up - next.Position.Up);
                Vector ground = state.Position + ((next.Position - state.Position) * share);
                return new Landing(ground.East, ground.North, seconds + (stepSeconds * share));
            }

            state = next;
            seconds += stepSeconds;
        }

        return new Landing(state.Position.East, state.Position.North, seconds);
    }

    /// <summary>One fourth-order Runge-Kutta step.</summary>
    private static State Step(State state, double drag, Vector wind, Vector spin, double seconds)
    {
        Vector velocity1 = state.Velocity;
        // Each sample needs the height there too, or the thinning air costs the method its accuracy.
        double height = state.Position.Up;
        Vector change1 = Acceleration(velocity1, height, drag, wind, spin);
        Vector velocity2 = velocity1 + (change1 * (seconds / 2));
        Vector change2 = Acceleration(velocity2, height + (velocity1.Up * seconds / 2), drag, wind, spin);
        Vector velocity3 = velocity1 + (change2 * (seconds / 2));
        Vector change3 = Acceleration(velocity3, height + (velocity2.Up * seconds / 2), drag, wind, spin);
        Vector velocity4 = velocity1 + (change3 * seconds);
        Vector change4 = Acceleration(velocity4, height + (velocity3.Up * seconds), drag, wind, spin);

        Vector moved = (velocity1 + ((velocity2 + velocity3) * 2) + velocity4) * (seconds / 6);
        Vector gained = (change1 + ((change2 + change3) * 2) + change4) * (seconds / 6);
        return new State(state.Position + moved, state.Velocity + gained);
    }

    private static Vector Acceleration(Vector velocity, double height, double drag, Vector wind, Vector spin)
    {
        Vector throughAir = velocity - wind;
        // High shells meet thinner air.
        double thinned = drag * Math.Exp(-height / AirScaleHeightMetres);
        Vector slowing = throughAir * (-thinned * throughAir.Length);
        Vector coriolis = new Vector(
            (spin.North * velocity.Up) - (spin.Up * velocity.North),
            (spin.Up * velocity.East) - (spin.East * velocity.Up),
            (spin.East * velocity.North) - (spin.North * velocity.East)) * -2;
        return slowing + coriolis + new Vector(0, 0, -Gravity);
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180;
}
