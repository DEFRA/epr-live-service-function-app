using System.Reflection;
using EPR.LiveService.FunctionApp.Authorisation;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Authorisation;

[TestClass]
public class HttpFunctionsTests
{
    // The middleware lets a function without the attribute through with no role check.
    [TestMethod]
    public void EveryHttpFunction_ShouldRequireARole()
    {
        var functions = typeof(AuthorizeFunctionAttribute).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .Where(method => method.GetCustomAttribute<FunctionAttribute>() is not null
                && method.GetParameters().Any(parameter =>
                    parameter.GetCustomAttribute<HttpTriggerAttribute>() is not null))
            .ToArray();

        functions.Should().NotBeEmpty();
        functions
            .Where(method => method.GetCustomAttribute<AuthorizeFunctionAttribute>() is not { Roles.Count: > 0 })
            .Select(method => $"{method.DeclaringType!.Name}.{method.Name}")
            .Should().BeEmpty();
    }
}
