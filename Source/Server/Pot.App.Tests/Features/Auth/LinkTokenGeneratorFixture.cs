using Pot.App.Features.Auth;
using Pot.TestUtils;
using Shouldly;

namespace Pot.App.Tests.Features.Auth;

public class LinkTokenGeneratorFixture : PotFixtureBase
{
    public class Create : LinkTokenGeneratorFixture
    {
        [Fact]
        public void Should_Return_A_Url_Safe_Token_With_At_Least_128_Bits_Of_Entropy()
        {
            var token = LinkTokenGenerator.Create();

            token.ShouldNotBeNullOrWhiteSpace();
            token.ShouldMatch("^[A-Za-z0-9_-]+$");

            Decode(token).Length.ShouldBeGreaterThanOrEqualTo(16);
        }

        [Fact]
        public void Should_Return_A_Different_Token_On_Each_Call()
        {
            var first = LinkTokenGenerator.Create();
            var second = LinkTokenGenerator.Create();

            first.ShouldNotBe(second);
        }
    }

    public class GetHash : LinkTokenGeneratorFixture
    {
        [Fact]
        public void Should_Hash_The_Token_Deterministically()
        {
            var token = LinkTokenGenerator.Create();

            var first = LinkTokenGenerator.GetHash(token);
            var second = LinkTokenGenerator.GetHash(token);

            first.ShouldBe(second);
        }

        [Fact]
        public void Should_Not_Store_The_Token_Itself()
        {
            var token = LinkTokenGenerator.Create();

            var hash = LinkTokenGenerator.GetHash(token);

            hash.ShouldNotBe(token);
        }
    }

    private static byte[] Decode(string token)
    {
        var padded = token.Replace('-', '+').Replace('_', '/');

        return Convert.FromBase64String(padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '='));
    }
}
