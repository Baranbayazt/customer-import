using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

public class DuplicateTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private Task<string> Codes(Guid jobId) => factory.Database.ScalarAsync<string>($"""
        SELECT coalesce(string_agg(row_number || ':' || error_codes[1], ',' ORDER BY row_number), '')
        FROM import_row_errors WHERE import_job_id = '{jobId}' AND error_type = 'Duplicate'
        """);

    [Fact]
    public async Task Repeated_national_id_in_one_file_keeps_the_first_row_only()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var id = CsvBuilder.NextNationalId();
        var csv = new CsvBuilder().Valid(id, "C-1").Valid().Valid(id, "C-3").Valid(id, "C-4").Build();

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("status").GetString().ShouldBe("PartiallyCompleted");
        job.GetProperty("successRows").GetInt32().ShouldBe(2);
        job.GetProperty("duplicateRows").GetInt32().ShouldBe(2);
        job.GetProperty("invalidRows").GetInt32().ShouldBe(0);
        (await Codes(job.GetProperty("id").GetGuid())).ShouldBe("4:DUPLICATE_NATIONAL_ID_IN_FILE,5:DUPLICATE_NATIONAL_ID_IN_FILE");
        (await factory.Database.ScalarAsync<string>($"SELECT external_customer_id FROM customers WHERE national_id = '{id}'")).ShouldBe("C-1");
    }

    [Fact]
    public async Task Duplicate_across_a_batch_boundary_is_still_detected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var id = CsvBuilder.NextNationalId();
        var csv = new CsvBuilder().Valid(id).ValidRows(1_200).Valid(id).Build(); // batch size is 1000 in tests

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("successRows").GetInt32().ShouldBe(1_201);
        (await Codes(job.GetProperty("id").GetGuid())).ShouldBe("1203:DUPLICATE_NATIONAL_ID_IN_FILE");
    }

    [Fact]
    public async Task Same_customer_number_with_different_national_ids_are_two_customers()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = new CsvBuilder().Valid(customerId: "C-SAME").Valid(customerId: "C-SAME").Build();

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("successRows").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task Customer_already_imported_by_another_file_is_an_existing_duplicate_and_unchanged()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var id = CsvBuilder.NextNationalId();
        await factory.UploadAndWaitAsync(client, new CsvBuilder().Valid(id, "C-ORIGINAL").Build());

        var second = await factory.UploadAndWaitAsync(client, new CsvBuilder().Valid(id, "C-NEW").Valid().Build());

        second.GetProperty("duplicateRows").GetInt32().ShouldBe(1);
        (await Codes(second.GetProperty("id").GetGuid())).ShouldBe("2:DUPLICATE_NATIONAL_ID_EXISTING");
        (await factory.Database.ScalarAsync<string>($"SELECT external_customer_id FROM customers WHERE national_id = '{id}'")).ShouldBe("C-ORIGINAL");
    }

    [Fact]
    public async Task Uploading_the_same_file_twice_is_allowed_and_imports_nothing_the_second_time()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = new CsvBuilder().ValidRows(5).Build();

        var first = await factory.UploadAndWaitAsync(client, csv);
        var second = await factory.UploadAndWaitAsync(client, csv);

        first.GetProperty("status").GetString().ShouldBe("Completed");
        second.GetProperty("status").GetString().ShouldBe("Failed");
        second.GetProperty("duplicateRows").GetInt32().ShouldBe(5);
        second.GetProperty("referenceNo").GetString().ShouldNotBe(first.GetProperty("referenceNo").GetString());
    }

    [Fact]
    public async Task Invalid_row_with_a_repeated_national_id_counts_as_invalid_not_duplicate()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var id = CsvBuilder.NextNationalId();
        var csv = new CsvBuilder().Valid(id).Raw($"C-2,,Yılmaz,{id},a@b.com,05321234567,1990-04-12,2024-01-15").Build();

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("invalidRows").GetInt32().ShouldBe(1);
        job.GetProperty("duplicateRows").GetInt32().ShouldBe(0);
    }
}
