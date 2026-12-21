using Pot.Data.Annotations;
using Pot.TestUtils;
using Shouldly;

namespace Pot.Data.Tests.Annotations;

public class EntityAttributeFixture : PotFixtureBase
{
    public class SmallString : EntityAttributeFixture
    {
        [Fact]
        public void Should_Limit_Strings_To_Fifty_Characters()
        {
            var attribute = new SmallStringAttribute();

            attribute.Length.ShouldBe(50);
        }
    }

    public class MediumString : EntityAttributeFixture
    {
        [Fact]
        public void Should_Limit_Strings_To_One_Hundred_Characters()
        {
            var attribute = new MediumStringAttribute();

            attribute.Length.ShouldBe(100);
        }
    }

    public class CiText : EntityAttributeFixture
    {
        [Fact]
        public void Should_Map_The_Column_To_The_Citext_Type()
        {
            var attribute = new CitextAttribute();

            attribute.TypeName.ShouldBe("citext");
        }
    }
}
