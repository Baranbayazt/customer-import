using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

public class UploadAndProcessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Control_characters_are_removed_from_the_file_name()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        // HttpClient refuses control characters in a file name, so the multipart body is written by hand,
        // the way a hostile client would send it (RFC 5987 filename*).
        const string boundary = "b0undary";
        var body = $"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename*=utf-8''mus%00teri%01.csv\r\n"
            + $"Content-Type: text/csv\r\n\r\n{new CsvBuilder().Valid().Build()}\r\n--{boundary}--\r\n";
        using var content = new StringContent(body, System.Text.Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse($"multipart/form-data; boundary={boundary}");

        var response = await client.PostAsync("/api/v1/imports", content);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fileName").GetString().ShouldBe("musteri.csv");
    }

    [Fact]
    public async Task Location_is_relative_whatever_the_host_header()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        client.DefaultRequestHeaders.Host = "evil.example:666";

        var response = await ApiFactory.UploadAsync(client, new CsvBuilder().Valid().Build());

        response.Headers.Location!.IsAbsoluteUri.ShouldBeFalse();
        response.Headers.Location.ToString().ShouldStartWith("/api/v1/imports/");
    }

    [Fact]
    public async Task Job_responses_are_never_cached()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/api/v1/imports");

        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task File_name_loses_invisible_characters_and_is_capped_at_255()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var spoofed = await factory.UploadAndWaitAsync(client, new CsvBuilder().Valid().Build(), "inv\u202Evsc\u200B.csv");
        var longName = await factory.UploadAndWaitAsync(client, new CsvBuilder().Valid().Build(), new string('a', 2_000) + ".csv");

        spoofed.GetProperty("fileName").GetString().ShouldBe("invvsc.csv");
        var name = longName.GetProperty("fileName").GetString()!;
        name.Length.ShouldBe(255);
        name.ShouldEndWith(".csv");
    }

    [Fact]
    public async Task Clean_file_is_accepted_at_once_and_fully_imported_in_the_background()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = new CsvBuilder().ValidRows(10_000).Build();

        var response = await ApiFactory.UploadAsync(client, csv);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var accepted = await response.Content.ReadFromJsonAsync<JsonElement>();
        accepted.GetProperty("status").GetString().ShouldBe("Pending");
        accepted.GetProperty("referenceNo").GetString()!.ShouldMatch(@"^IMP-\d{8}-\d{6}$");
        accepted.GetProperty("totalRows").GetInt32().ShouldBe(10_000);
        response.Headers.Location!.ToString().ShouldEndWith($"/api/v1/imports/{accepted.GetProperty("id").GetGuid()}");

        var id = accepted.GetProperty("id").GetGuid();
        await factory.Services.GetRequiredServiceAwaiter().WaitAsync(id).WaitAsync(TimeSpan.FromSeconds(60));
        var job = await client.GetFromJsonAsync<JsonElement>($"/api/v1/imports/{id}");

        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("successRows").GetInt32().ShouldBe(10_000);
        job.GetProperty("processedRows").GetInt32().ShouldBe(10_000);
        job.GetProperty("progressPercent").GetDouble().ShouldBe(100);
        job.GetProperty("startedAt").ValueKind.ShouldBe(JsonValueKind.String);
        job.GetProperty("completedAt").ValueKind.ShouldBe(JsonValueKind.String);
        (await factory.Database.ScalarAsync<long>($"SELECT count(*) FROM customers WHERE source_import_job_id = '{id}'")).ShouldBe(10_000);
    }

    [Fact]
    public async Task Customer_row_keeps_normalised_values_and_audit_columns()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var nationalId = CsvBuilder.NextNationalId();
        var csv = new CsvBuilder().Raw($"C-77, Ayşe ,Yılmaz,{nationalId},AYSE@Ornek.com,+90 532 123 45 67,12.04.1990,2024-01-15 09:30:00").Build();

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("status").GetString().ShouldBe("Completed");
        var row = await factory.Database.ScalarAsync<string>($"""
            SELECT concat_ws('|', external_customer_id, first_name, email, phone, birth_date::text,
                             created_date AT TIME ZONE 'UTC', created_date = modified_date, is_active, source_row_number)
            FROM customers WHERE national_id = '{nationalId}'
            """);
        row.ShouldBe("C-77|Ayşe|ayse@ornek.com|+905321234567|1990-04-12|2024-01-15 06:30:00|t|t|2");
    }

    [Fact]
    public async Task Semicolon_delimited_file_with_bom_is_imported()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = "﻿" + new CsvBuilder(';').ValidRows(3).Build();

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("successRows").GetInt32().ShouldBe(3);
    }
}

internal static class AwaiterExtensions
{
    public static ImportCompletionAwaiter GetRequiredServiceAwaiter(this IServiceProvider services) =>
        (ImportCompletionAwaiter)services.GetService(typeof(ImportCompletionAwaiter))!;
}
