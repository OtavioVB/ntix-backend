using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>Paginação genérica (REQ17, RN2): página a partir de 1, tamanho de 1 a 50, padrão 20.</summary>
public sealed class PageValueObjectTests
{
    private const string INVALID_CODE = "SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE";

    [Fact]
    public void Given_NoPage_When_Building_Should_DefaultToFirstPageOfTwenty()
    {
        // Act
        var page = PageValueObject.Build(null, null, INVALID_CODE);

        // Assert
        Assert.True(page.IsValid);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(0, page.Offset);
    }

    [Fact]
    public void Given_ThirdPageOfTen_When_Building_Should_OffsetTwenty()
    {
        // Act
        var page = PageValueObject.Build(3, 10, INVALID_CODE);

        // Assert
        Assert.True(page.IsValid);
        Assert.Equal(20, page.Offset);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 51)]
    [InlineData(2, -5)]
    public void Given_PageOrSizeOutOfRange_When_Building_Should_RefuseWithTheCodeOfTheCaller(int page, int pageSize)
    {
        // Act
        var result = PageValueObject.Build(page, pageSize, INVALID_CODE);

        // Assert
        Assert.False(result.IsValid);
        Assert.Equal(INVALID_CODE, Assert.Single(result.MethodResult.Notifications).Code);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public void Given_PageSizeAtTheLimits_When_Building_Should_Accept(int pageSize)
    {
        // Act
        var page = PageValueObject.Build(1, pageSize, INVALID_CODE);

        // Assert
        Assert.True(page.IsValid);
        Assert.Equal(pageSize, page.PageSize);
    }

    [Fact]
    public void Given_PageAboveTheCeiling_When_Building_Should_RefuseWithSalesOrderCode()
    {
        // Act
        var result = PageValueObject.Build(PageValueObject.MAX_PAGE + 1, 20, INVALID_CODE);

        // Assert (teto de página)
        Assert.False(result.IsValid);
        Assert.Equal(INVALID_CODE, Assert.Single(result.MethodResult.Notifications).Code);
    }

    [Fact]
    public void Given_PageAtTheCeiling_When_Building_Should_Accept()
    {
        // Act
        var page = PageValueObject.Build(PageValueObject.MAX_PAGE, 20, INVALID_CODE);

        // Assert
        Assert.True(page.IsValid);
        Assert.Equal(PageValueObject.MAX_PAGE, page.Page);
    }

    [Fact]
    public void Given_PageAtTheCeilingWithMaxSize_When_Building_Should_ComputeOffsetWithoutOverflow()
    {
        // Act
        var page = PageValueObject.Build(PageValueObject.MAX_PAGE, PageValueObject.MAX_PAGE_SIZE, INVALID_CODE);

        // Assert: (10000 - 1) * 50 = 499950
        Assert.True(page.IsValid);
        Assert.Equal(499_950, page.Offset);
    }
}
