using IsikPass.Api.Domain;

namespace IsikPass.Api.Tests.Domain;

public class ReviewTests
{
    [Theory]
    [InlineData("Ayşe Demir", "Ayşe D.")]
    [InlineData("Mehmet Ali Yılmaz", "Mehmet Y.")]
    [InlineData("Cher", "Cher")]
    public void Short_name_keeps_the_first_name_and_last_initial(string fullName, string expected) =>
        Assert.Equal(expected, Review.ShortName(fullName));
}
