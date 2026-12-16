using System.Reflection;
using Microsoft.Data.SqlClient;

namespace CMS.API.Tests.Fakes;

/// <summary>Builds the exceptions SQL Server raises. SqlClient has no public way to create one, hence the reflection.</summary>
public static class SqlExceptions
{
    /// <summary>Error 547: a foreign key (or check constraint) refused the statement.</summary>
    public const int ConstraintViolation = 547;

    public static SqlException Create(int number, string message = "Simulated SQL Server error")
    {
        const BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        var errorConstructor = typeof(SqlError).GetConstructors(nonPublic).OrderBy(c => c.GetParameters().Length).First();
        var error = errorConstructor.Invoke(errorConstructor.GetParameters().Select(p => p.Name switch
        {
            "infoNumber" => number,
            "errorMessage" => message,
            _ when p.ParameterType == typeof(string) => string.Empty,
            _ => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null,
        }).ToArray());

        var errors = Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        typeof(SqlErrorCollection).GetMethod("Add", nonPublic)!.Invoke(errors, [error]);
        return (SqlException)typeof(SqlException)
            .GetMethod("CreateException", nonPublic, [typeof(SqlErrorCollection), typeof(string)])!
            .Invoke(null, [errors, "16.0"])!;
    }
}
