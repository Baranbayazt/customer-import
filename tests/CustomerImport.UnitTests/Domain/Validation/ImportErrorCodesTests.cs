using System.Reflection;
using CustomerImport.Domain.Validation;

namespace CustomerImport.UnitTests.Domain.Validation;

public class ImportErrorCodesTests
{
    public static TheoryData<string> AllCodes()
    {
        var data = new TheoryData<string>();
        foreach (var field in typeof(ImportErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral))
        {
            data.Add((string)field.GetRawConstantValue()!);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllCodes))]
    public void Every_code_has_a_turkish_message(string code)
    {
        ImportErrorCodes.Message(code).ShouldNotBeNullOrWhiteSpace();
        ImportErrorCodes.Message(code).ShouldEndWith(".");
    }

    [Fact]
    public void Composed_message_keeps_code_order()
    {
        var message = ImportErrorCodes.ComposeMessage([ImportErrorCodes.InvalidNationalIdChecksum, ImportErrorCodes.InvalidEmail]);

        message.ShouldBe("T.C. kimlik numarasının kontrol haneleri hatalı. E-posta adresi geçersiz.");
    }

    [Fact]
    public void Unknown_code_is_a_programming_error()
    {
        Should.Throw<KeyNotFoundException>(() => ImportErrorCodes.Message("NOPE"));
    }
}
