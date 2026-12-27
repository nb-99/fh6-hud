using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Fh6Hud.Telemetry;

namespace Fh6Hud.Simulator;

/// <summary>
/// Sends synthetic FH6 "Data Out" packets to the HUD so it can be developed
/// and tested without the game running.
/// </summary>
public static class Program
{
    private const float MaxRpm = 7000f;
    private const float IdleRpm = 900f;
    private const float MaxPowerWatts = 320_000f;

    // The simulated "game" upshifts here; the HUD's shift advisor learns the
    // power curve and typically lands a bit below this, so the SHIFT indicator
    // flashes briefly in every gear.
    private const float SimShiftRpm = 6900f;

    // Road speed (m/s) at redline per gear — i.e. real-feeling gear ratios.
    private static readonly float[] GearTopSpeedMs = { 22.5f, 34.8f, 47.8f, 61.2f, 76.5f, 90f };

    private static int GearForSpeed(float speed)
    {
        for (int g = 0; g < GearTopSpeedMs.Length; g++)
        {
            if (speed <= GearTopSpeedMs[g] * (SimShiftRpm / MaxRpm))
            {
                return g + 1;
            }
        }

        return GearTopSpeedMs.Length;
    }

    private static float RpmFor(float speed, int gear)
    {
        if (speed < 0.1f)
        {
            return IdleRpm;
        }

        float topSpeed = GearTopSpeedMs[Math.Clamp(gear - 1, 0, GearTopSpeedMs.Length - 1)];
        return Math.Max(IdleRpm, speed / topSpeed * MaxRpm);
    }

    // Power ramps to a 320 kW peak at 5600 RPM, then falls off 18% toward
    // redline — the falloff is what creates a pre-redline optimal shift point.
    private static float PowerW(float rpm) =>
        rpm <= 5600f
            ? 150_000f + (rpm - 1000f) * ((MaxPowerWatts - 150_000f) / 4600f)
            : MaxPowerWatts * (1f - 0.18f * (rpm - 5600f) / 1400f);

    public static async Task<int> Main(string[] args)
    {
        int port = 45000;
        double rate = 60;
        double seconds = 30;
        var scenario = "launch";

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--port" when i + 1 < args.Length: port = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--rate" when i + 1 < args.Length: rate = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--seconds" when i + 1 < args.Length: seconds = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--scenario" when i + 1 < args.Length: scenario = args[++i]; break;
                case "--help":
                    Console.WriteLine("Usage: Fh6Hud.Simulator [--port 45000] [--rate 60] [--seconds 30] [--scenario cruise|launch|grip|race|bumps]");
                    return 0;
            }
        }

        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        var target = new IPEndPoint(IPAddress.Loopback, port);
        var stopwatch = Stopwatch.StartNew();
        long sent = 0;
        long lastCount = 0;
        var nextTick = TimeSpan.Zero;
        var interval = TimeSpan.FromSeconds(1.0 / rate);

        Console.WriteLine($"Simulating FH6 telemetry -> 127.0.0.1:{port} at {rate:0.##} Hz for {seconds:0.#}s (scenario: {scenario})");

        while (stopwatch.Elapsed.TotalSeconds < seconds)
        {
            if (stopwatch.Elapsed < nextTick)
            {
                await Task.Delay(1).ConfigureAwait(false);
                continue;
            }

            nextTick += interval;
            var packet = BuildPacket(stopwatch.Elapsed.TotalSeconds, scenario);
            socket.SendTo(packet, target);
            sent++;

            if (sent - lastCount >= rate * 2)
            {
                lastCount = sent;
                Console.WriteLine($"  {sent} packets sent ({sent / stopwatch.Elapsed.TotalSeconds:0.#}/s)");
            }
        }

        Console.WriteLine($"Done. {sent} packets sent.");
        return 0;
    }

    private static byte[] BuildPacket(double t, string scenario)
    {
        float speed;
        float fl;
        float fr;
        float rl;
        float rr;

        switch (scenario)
        {
            case "cruise":
                speed = 22f + (float)Math.Sin(t / 5) * 3f;
                float warmup = Math.Clamp((float)t / 25f, 0f, 1f);
                fl = 60f + 50f * warmup + (float)Math.Sin(t / 3) * 2f;
                fr = 60f + 50f * warmup + (float)Math.Cos(t / 3) * 2f;
                rl = 58f + 48f * warmup + (float)Math.Sin(t / 4) * 2f;
                rr = 58f + 48f * warmup + (float)Math.Cos(t / 4) * 2f;
                break;

            case "grip":
            case "bumps":
                speed = 30f;
                fl = fr = rl = rr = 80f;
                break;

            case "race":
                speed = RaceSpeed(t % RaceCycleSeconds);
                fl = fr = rl = rr = 85f;
                break;

            case "launch":
            default:
                double cycle = t % 10.0;
                speed = cycle switch
                {
                    < 0.5 => 0f,
                    < 7.5 => (float)((cycle - 0.5) / 7.0 * 90f),
                    < 8.5 => 90f,
                    _ => (float)(90f * (1 - (cycle - 8.5) / 1.5)),
                };
                float launcherTemp = Math.Clamp((float)(t % 12.0) / 10f, 0f, 1f);
                fl = 70f + 45f * launcherTemp;
                fr = fl + 2f;
                rl = fl - 2f;
                rr = fl + 1f;
                break;
        }

        int gear = GearForSpeed(speed);
        float rpm = RpmFor(speed, gear);
        float power = PowerW(rpm);

        var builder = new Fh6PacketBuilder()
            .IsRaceOn(1)
            .TimestampMs((uint)(t * 1000) % 1_000_000u)
            .EngineMaxRpm(MaxRpm)
            .CurrentEngineRpm(rpm)
            .RollingAt(speed)
            .PowerWatts(power)
            .TorqueNm(450f)
            .TireTempC(fl, fr, rl, rr)
            .SuspensionTravel(Travel(t, 0), Travel(t, 1.3), Travel(t, 2.1), Travel(t, 3.7))
            .Accel(255)
            .Gear((byte)gear);

        return (scenario switch
        {
            "grip" => ApplyGripPhase(builder, t),
            "bumps" => ApplyBumps(builder, t),
            "race" => ApplyRace(builder, t % RaceCycleSeconds),
            // The launch scenario ends each pull by braking to a stop.
            "launch" when t % 10.0 >= 8.5 => builder.Accel(0).Brake(255),
            _ => builder,
        }).Build();
    }

    /// <summary>Suspension on a slightly uneven road, moving around half travel.</summary>
    private static float Travel(double t, double phase) =>
        (float)(0.5 + 0.08 * Math.Sin(t * 7 + phase) + 0.04 * Math.Sin(t * 23 + phase * 2));

    /// <summary>
    /// A bump every 2 s that uses up the travel: the front axle first, then the
    /// rear 0.2 s later. Every second bump only hits the left side.
    /// </summary>
    private static Fh6PacketBuilder ApplyBumps(Fh6PacketBuilder builder, double t)
    {
        double front = t % 2.0;
        double rear = front - 0.2;
        bool leftOnly = (int)(t / 2.0) % 2 == 1;
        float Hit(double since, double phase, bool hit) =>
            hit && since is >= 0 and < 0.2
                ? Math.Clamp(0.5f + 0.6f * (float)Math.Sin(since / 0.2 * Math.PI), 0f, 1f)
                : Travel(t, phase);
        return builder.SuspensionTravel(
            Hit(front, 0, hit: true),
            Hit(front, 1.3, !leftOnly),
            Hit(rear, 2.1, hit: true),
            Hit(rear, 3.7, !leftOnly));
    }

    // Three laps of about 12 s with changing speed (lap 2 is slower, lap 3
    // faster than lap 1), then free roam for the rest of the cycle.
    private const double RaceLapSeconds = 12;
    private const double RaceCycleSeconds = 45;
    private const double RaceOmega = 2 * Math.PI / RaceLapSeconds;
    private static readonly double[] RaceLapPace = { 1.0, 0.95, 1.08 };

    private static double RaceLapLength(double lapTime) =>
        35 * lapTime + 5 / RaceOmega * (1 - Math.Cos(lapTime * RaceOmega));

    private static (int Lap, double LapTime) RaceLap(double t)
    {
        int lap = 0;
        while (lap < RaceLapPace.Length && t >= RaceLapSeconds / RaceLapPace[lap])
        {
            t -= RaceLapSeconds / RaceLapPace[lap];
            lap++;
        }

        return (lap, t);
    }

    private static float RaceSpeed(double t)
    {
        var (lap, lapTime) = RaceLap(t);
        if (lap >= RaceLapPace.Length)
        {
            return 20f;
        }

        double pace = RaceLapPace[lap];
        return (float)(pace * (35 + 5 * Math.Sin(lapTime * pace * RaceOmega)));
    }

    private static Fh6PacketBuilder ApplyRace(Fh6PacketBuilder builder, double t)
    {
        var (lap, lapTime) = RaceLap(t);
        if (lap >= RaceLapPace.Length)
        {
            return builder;
        }

        float LapSeconds(int index) => (float)(RaceLapSeconds / RaceLapPace[index]);
        float last = lap == 0 ? 0f : LapSeconds(lap - 1);
        float best = lap == 0 ? 0f : Enumerable.Range(0, lap).Min(LapSeconds);
        double distance = lap * RaceLapLength(RaceLapSeconds) + RaceLapLength(lapTime * RaceLapPace[lap]);
        return builder.Race((ushort)lap, (float)lapTime, last, best, (float)t, (float)distance, position: 3);
    }

    /// <summary>
    /// Cycles through the grip panel's states, 2 s each: clean cornering,
    /// understeer, oversteer with countersteer, rear wheelspin, front lockup.
    /// </summary>
    private static Fh6PacketBuilder ApplyGripPhase(Fh6PacketBuilder builder, double t)
    {
        switch ((int)(t / 2.0) % 5)
        {
            case 0:
                builder.Steer(40).YawRate(0.4f)
                    .TireSlipAngle(0.6f, 0.6f, 0.55f, 0.55f)
                    .TireCombinedSlip(0.6f, 0.7f, 0.55f, 0.65f);
                break;
            case 1:
                builder.Steer(90).YawRate(0.3f)
                    .TireSlipAngle(1.4f, 1.5f, 0.7f, 0.7f)
                    .TireCombinedSlip(1.4f, 1.5f, 0.7f, 0.8f);
                break;
            case 2:
                builder.Steer(-60).YawRate(0.8f)
                    .TireSlipAngle(0.7f, 0.7f, 1.7f, 1.6f)
                    .TireCombinedSlip(0.7f, 0.8f, 1.7f, 1.6f);
                break;
            case 3:
                builder.TireSlipRatio(0.1f, 0.1f, 1.8f, 1.6f)
                    .TireCombinedSlip(0.1f, 0.1f, 1.8f, 1.6f);
                break;
            default:
                builder.Accel(0).Brake(255)
                    .TireSlipRatio(-1.6f, -1.4f, -0.6f, -0.6f)
                    .TireCombinedSlip(1.6f, 1.4f, 0.6f, 0.6f);
                break;
        }

        return builder;
    }
}
