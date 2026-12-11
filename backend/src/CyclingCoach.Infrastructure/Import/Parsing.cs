using System.Globalization;
using System.Xml.Linq;
using CyclingCoach.Domain.Entities;
using Dynastream.Fit;
using DateTime = System.DateTime;

namespace CyclingCoach.Infrastructure.Import;

public class ImportException(string message) : Exception(message);

public record ParsedActivity(string? Name, DateTime StartUtc, List<ActivitySample> Samples);

/// <summary>Lee FIT, TCX y CSV. Lanza <see cref="ImportException"/> con mensaje legible si el archivo no sirve.</summary>
public static class ActivityParser
{
    public static (string Format, ParsedActivity Data) Parse(string fileName, byte[] bytes)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        try
        {
            return ext switch
            {
                ".fit" => ("fit", Fit(bytes)),
                ".tcx" => ("tcx", Tcx(bytes)),
                ".csv" => ("csv", Csv(bytes)),
                _ => throw new ImportException($"Formato '{ext}' no soportado. Usa .fit, .tcx o .csv.")
            };
        }
        catch (ImportException) { throw; }
        catch (Exception ex) when (ex is FitException or System.Xml.XmlException or FormatException or InvalidOperationException)
        {
            throw new ImportException($"El archivo está dañado o no tiene el formato esperado ({ex.Message}).");
        }
    }

    // ---------- FIT ----------
    static ParsedActivity Fit(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        var decode = new Decode();
        if (!decode.IsFIT(ms)) throw new ImportException("No es un archivo FIT válido.");
        ms.Position = 0;
        if (!decode.CheckIntegrity(ms)) throw new ImportException("El archivo FIT falló la comprobación de integridad (CRC).");
        ms.Position = 0;

        var rows = new List<(DateTime T, RecordMesg R)>();
        var broadcaster = new MesgBroadcaster();
        decode.MesgEvent += broadcaster.OnMesg;
        decode.MesgDefinitionEvent += broadcaster.OnMesgDefinition;
        broadcaster.RecordMesgEvent += (_, e) =>
        {
            var r = (RecordMesg)e.mesg;
            var t = r.GetTimestamp();
            if (t is not null) rows.Add((t.GetDateTime(), r));
        };
        decode.Read(ms);

        if (rows.Count == 0) throw new ImportException("El archivo FIT no contiene registros de actividad.");
        var start = rows[0].T;
        var samples = rows.Select(x =>
        {
            var r = x.R;
            return new ActivitySample
            {
                ElapsedSeconds = (int)(x.T - start).TotalSeconds,
                PowerWatts = r.GetPower(),
                HeartRate = r.GetHeartRate(),
                Cadence = r.GetCadence(),
                SpeedMps = r.GetEnhancedSpeed() ?? (double?)r.GetSpeed(),
                AltitudeMeters = r.GetEnhancedAltitude() ?? (double?)r.GetAltitude(),
                DistanceMeters = r.GetDistance(),
                Latitude = r.GetPositionLat() is { } la ? la * (180.0 / Math.Pow(2, 31)) : null,
                Longitude = r.GetPositionLong() is { } lo ? lo * (180.0 / Math.Pow(2, 31)) : null,
            };
        }).ToList();
        return new(null, DateTime.SpecifyKind(start, DateTimeKind.Utc), samples);
    }

    // ---------- TCX ----------
    static ParsedActivity Tcx(byte[] bytes)
    {
        var doc = XDocument.Load(new MemoryStream(bytes));
        var points = doc.Descendants().Where(e => e.Name.LocalName == "Trackpoint").ToList();
        if (points.Count == 0) throw new ImportException("El archivo TCX no contiene puntos de registro (Trackpoint).");

        static XElement? Child(XElement p, string n) => p.Descendants().FirstOrDefault(e => e.Name.LocalName == n);
        static double? D(XElement? e) => e is not null && double.TryParse(e.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

        DateTime? start = null;
        var samples = new List<ActivitySample>();
        foreach (var p in points)
        {
            if (Child(p, "Time") is not { } te || !DateTime.TryParse(te.Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)) continue;
            start ??= t;
            samples.Add(new ActivitySample
            {
                ElapsedSeconds = (int)(t - start.Value).TotalSeconds,
                PowerWatts = (int?)D(Child(p, "Watts")),
                HeartRate = (int?)D(Child(p, "HeartRateBpm") is { } hr ? Child(hr, "Value") : null),
                Cadence = (int?)D(Child(p, "Cadence")),
                SpeedMps = D(Child(p, "Speed")),
                AltitudeMeters = D(Child(p, "AltitudeMeters")),
                DistanceMeters = D(Child(p, "DistanceMeters")),
                Latitude = D(Child(p, "LatitudeDegrees")),
                Longitude = D(Child(p, "LongitudeDegrees")),
            });
        }
        if (start is null) throw new ImportException("El archivo TCX no tiene marcas de tiempo válidas.");
        return new(null, DateTime.SpecifyKind(start.Value, DateTimeKind.Utc), samples);
    }

    // ---------- CSV ----------
    // Cabeceras reconocidas (sin distinguir mayúsculas). Se exige al menos una columna de tiempo y una de datos.
    static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["time"] = "time", ["timestamp"] = "time", ["seconds"] = "elapsed", ["secs"] = "elapsed", ["elapsed"] = "elapsed",
        ["power"] = "power", ["watts"] = "power", ["hr"] = "hr", ["heartrate"] = "hr", ["heart_rate"] = "hr", ["bpm"] = "hr",
        ["cadence"] = "cad", ["cad"] = "cad", ["rpm"] = "cad", ["speed"] = "speed", ["altitude"] = "alt", ["elevation"] = "alt",
        ["distance"] = "dist", ["lat"] = "lat", ["latitude"] = "lat", ["lon"] = "lon", ["lng"] = "lon", ["longitude"] = "lon",
    };

    static ParsedActivity Csv(byte[] bytes)
    {
        var lines = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2) throw new ImportException("El CSV está vacío o solo tiene cabecera.");
        var sep = lines[0].Count(c => c == ';') > lines[0].Count(c => c == ',') ? ';' : ',';
        var cols = lines[0].Split(sep).Select(h => Aliases.GetValueOrDefault(h.Trim().Trim('"'), "")).ToArray();
        int Idx(string k) => Array.IndexOf(cols, k);
        int iTime = Idx("time"), iEl = Idx("elapsed");
        if (iTime < 0 && iEl < 0) throw new ImportException("El CSV necesita una columna de tiempo: time, timestamp, seconds o elapsed.");
        if (!cols.Any(c => c is "power" or "hr" or "cad" or "speed" or "alt")) throw new ImportException("El CSV no tiene columnas de datos reconocibles (power, hr, cadence, speed, altitude).");

        double? Num(string[] f, int i) => i >= 0 && i < f.Length && double.TryParse(f[i].Trim().Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        var start = DateTime.UtcNow;
        DateTime? first = null;
        var samples = new List<ActivitySample>();
        foreach (var line in lines.Skip(1))
        {
            var f = line.Split(sep);
            double elapsed;
            if (iTime >= 0 && iTime < f.Length && DateTime.TryParse(f[iTime].Trim('"'), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t))
            { first ??= t; elapsed = (t - first.Value).TotalSeconds; }
            else if (Num(f, iEl) is { } e) elapsed = e;
            else continue;
            samples.Add(new ActivitySample
            {
                ElapsedSeconds = (int)elapsed, PowerWatts = (int?)Num(f, Idx("power")), HeartRate = (int?)Num(f, Idx("hr")),
                Cadence = (int?)Num(f, Idx("cad")), SpeedMps = Num(f, Idx("speed")), AltitudeMeters = Num(f, Idx("alt")),
                DistanceMeters = Num(f, Idx("dist")), Latitude = Num(f, Idx("lat")), Longitude = Num(f, Idx("lon")),
            });
        }
        if (samples.Count == 0) throw new ImportException("El CSV no tiene filas válidas.");
        // Sin marca de tiempo absoluta, la fecha de inicio es la de importación (se indica en la respuesta).
        return new(null, first is { } fs ? DateTime.SpecifyKind(fs, DateTimeKind.Utc) : start, samples);
    }
}
