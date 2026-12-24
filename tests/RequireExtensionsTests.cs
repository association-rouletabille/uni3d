using System;
using Xunit;

namespace Uni3D.Tests;

public sealed class RequireExtensionsTests
{
    private sealed record Holder(string? Text, int? Number);

    [Fact]
    public void ReturnsTheSameObject()
    {
        object? value = new();

        Assert.Same(value, value.Require());
    }

    [Theory]
    [InlineData(42)]
    [InlineData(0)]   // the default value isn't null
    public void ReturnsTheValueOfANullableStruct(int expected)
    {
        int? value = expected;

        int actual = value.Require();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ThrowsOnANullObject()
    {
        string? text = null;

        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() => text.Require());

        Assert.Equal("text", error.ParamName);
        Assert.StartsWith("'text' is required but was null.", error.Message);
    }

    [Fact]
    public void ThrowsOnANullStruct()
    {
        int? number = null;

        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() => number.Require());

        Assert.Equal("number", error.ParamName);
        Assert.StartsWith("'number' is required but was null.", error.Message);
    }

    [Fact]
    public void NamesTheWholeExpressionThatWasNull()
    {
        Holder holder = new(null, null);

        Assert.Equal("holder.Text", Assert.Throws<ArgumentNullException>(() => holder.Text.Require()).ParamName);
        Assert.Equal("holder.Number", Assert.Throws<ArgumentNullException>(() => holder.Number.Require()).ParamName);
    }

    [Fact]
    public void UsesTheGivenNameInstead()
    {
        string? text = null;
        int? number = null;

        Assert.Equal("custom", Assert.Throws<ArgumentNullException>(() => text.Require("custom")).ParamName);
        Assert.Equal("custom", Assert.Throws<ArgumentNullException>(() => number.Require("custom")).ParamName);
    }
}
