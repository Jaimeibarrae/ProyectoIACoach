using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyclingCoach.Infrastructure.Import;
using CyclingCoach.Infrastructure.Persistence;
using Dynastream.Fit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class ActivityImportTests
{
    static async Task<HttpClient> ClientWithProfile()
    {
        var dbName = Guid.NewGuid().ToString();
        var c = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(x => x.ServiceType.FullName!.Contains("DbContextOptions")).ToList()) s.Remove(d);
            s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        })).CreateClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "T" });
        return c;
    }

    static async Task<JsonElement> Upload(HttpClient c, string name, byte[] bytes)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "files", name } };
        var res = await c.PostAsync("/api/activities/import", form);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    const string Csv = "time,power,hr,cadence,altitude\n2026-05-01T10:00:00Z,200,120,90,100\n2026-05-01T10:00:01Z,220,125,92,101\n2026-05-01T10:00:02Z,240,130,94,110\n";

    [Fact]
    public async Task Csv_import_computes_summary_and_rejects_duplicate()
    {
        var c = await ClientWithProfile();
        var r1 = await Upload(c, "ride.csv", Encoding.UTF8.GetBytes(Csv));
        Assert.Equal(1, r1.GetProperty("imported").GetInt32());
        var id = r1.GetProperty("results")[0].GetProperty("activityId").GetGuid();

        var r2 = await Upload(c, "copy.csv", Encoding.UTF8.GetBytes(Csv));
        Assert.Equal(1, r2.GetProperty("duplicates").GetInt32());

        var act = (await c.GetFromJsonAsync<JsonElement>($"/api/activities/{id}")).GetProperty("activity");
        Assert.Equal(220, act.GetProperty("avgPowerWatts").GetInt32());
        Assert.Equal(240, act.GetProperty("maxPowerWatts").GetInt32());
        Assert.Equal(2, act.GetProperty("durationSeconds").GetInt32());
        Assert.Equal(10, act.GetProperty("elevationGainMeters").GetDouble());   // 100 → 110
    }

    [Fact]
    public async Task Tcx_import_reads_power_and_hr()
    {
        const string tcx = """
            <?xml version="1.0"?><TrainingCenterDatabase xmlns="http://www.garmin.com/xmlschemas/TrainingCenterDatabase/v2" xmlns:x="http://www.garmin.com/xmlschemas/ActivityExtension/v2">
            <Activities><Activity Sport="Biking"><Lap StartTime="2026-05-01T10:00:00Z"><Track>
            <Trackpoint><Time>2026-05-01T10:00:00Z</Time><DistanceMeters>0</DistanceMeters><HeartRateBpm><Value>140</Value></HeartRateBpm><Extensions><x:TPX><x:Watts>250</x:Watts></x:TPX></Extensions></Trackpoint>
            <Trackpoint><Time>2026-05-01T10:00:10Z</Time><DistanceMeters>100</DistanceMeters><HeartRateBpm><Value>150</Value></HeartRateBpm><Extensions><x:TPX><x:Watts>270</x:Watts></x:TPX></Extensions></Trackpoint>
            </Track></Lap></Activity></Activities></TrainingCenterDatabase>
            """;
        var (fmt, p) = ActivityParser.Parse("a.tcx", Encoding.UTF8.GetBytes(tcx));
        Assert.Equal("tcx", fmt);
        Assert.Equal(2, p.Samples.Count);
        Assert.Equal(250, p.Samples[0].PowerWatts);
        Assert.Equal(150, p.Samples[1].HeartRate);
        Assert.Equal(10, p.Samples[1].ElapsedSeconds);
    }

    [Fact]
    public void Fit_roundtrip()
    {
        var ms = new MemoryStream();
        var enc = new Encode(ProtocolVersion.V20);
        enc.Open(ms);
        enc.Write(new FileIdMesg());
        var t0 = new Dynastream.Fit.DateTime(1_100_000_000);
        for (uint i = 0; i < 3; i++)
        {
            var r = new RecordMesg();
            r.SetTimestamp(new Dynastream.Fit.DateTime(t0.GetTimeStamp() + i));
            r.SetPower((ushort)(200 + i * 10)); r.SetHeartRate((byte)(130 + i)); r.SetCadence(90);
            enc.Write(r);
        }
        enc.Close();

        var (fmt, p) = ActivityParser.Parse("x.fit", ms.ToArray());
        Assert.Equal("fit", fmt);
        Assert.Equal(3, p.Samples.Count);
        Assert.Equal(210, p.Samples[1].PowerWatts);
        Assert.Equal(2, p.Samples[2].ElapsedSeconds);
    }

    [Theory]
    [InlineData("bad.fit", "not a fit file")]
    [InlineData("bad.tcx", "<not-closed")]
    [InlineData("bad.csv", "foo,bar\n1,2\n")]
    [InlineData("bad.gpx", "<gpx/>")]
    public void Invalid_files_give_readable_errors(string name, string content)
        => Assert.Throws<ImportException>(() => ActivityParser.Parse(name, Encoding.UTF8.GetBytes(content)));

    [Fact]
    public async Task One_bad_file_does_not_cancel_the_rest()
    {
        var c = await ClientWithProfile();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(Encoding.UTF8.GetBytes("junk")), "files", "bad.fit" },
            { new ByteArrayContent(Encoding.UTF8.GetBytes(Csv)), "files", "ok.csv" },
        };
        var json = await (await c.PostAsync("/api/activities/import", form)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, json.GetProperty("imported").GetInt32());
        Assert.Equal(1, json.GetProperty("failed").GetInt32());
    }

    [Fact]
    public async Task Import_without_profile_is_409()
    {
        var c = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(x => x.ServiceType.FullName!.Contains("DbContextOptions")).ToList()) s.Remove(d);
            s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        })).CreateClient();
        var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(Csv)), "files", "a.csv" } };
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync("/api/activities/import", form)).StatusCode);
    }
}
