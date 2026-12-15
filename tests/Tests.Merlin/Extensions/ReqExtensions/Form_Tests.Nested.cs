// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;

namespace Merlin.Extensions.ReqExtensions_Tests;

public partial class Form_Tests
{
	// dotted names (address.street) bind nested objects; lists of objects (items[0].name) are not supported
	public class Nested
	{
		[Fact]
		public async Task Binds_Nested_Object()
		{
			// Arrange
			var (street, postcode) = (Rnd.Str, Rnd.Str);

			// Act
			var result = await Bind<OrderDto>($"address.street={street}&address.post_code={postcode}");

			// Assert
			var address = result.AssertOk().Address;
			Assert.Equal(street, address?.Street);
			Assert.Equal(postcode, address?.Postcode);
		}

		[Fact]
		public async Task Binds_Nested_And_Top_Level_Fields_Together()
		{
			// Arrange
			var (name, street) = (Rnd.Str, Rnd.Str);

			// Act
			var result = await Bind<OrderDto>($"name={name}&address.street={street}");

			// Assert
			var order = result.AssertOk();
			Assert.Equal(name, order.Name);
			Assert.Equal(street, order.Address?.Street);
		}

		[Fact]
		public async Task Ignores_Case_In_Each_Part()
		{
			// Arrange
			var street = Rnd.Str;

			// Act
			var result = await Bind<OrderDto>($"ADDRESS.Street={street}");

			// Assert
			Assert.Equal(street, result.AssertOk().Address?.Street);
		}

		[Fact]
		public async Task Binds_Deeper_Nesting_With_Numbers_From_Strings()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>("address.geo.lat=51.5&address.geo.lng=-0.1");

			// Assert
			var geo = result.AssertOk().Address?.Geo;
			Assert.Equal(51.5, geo?.Lat);
			Assert.Equal(-0.1, geo?.Lng);
		}

		[Fact]
		public async Task Binds_Nested_Checkbox()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>("address.verified=on");

			// Assert
			Assert.True(result.AssertOk().Address?.Verified);
		}

		[Fact]
		public async Task Binds_Nested_Repeated_Field_As_Array()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>("address.lines=a&address.lines=b");

			// Assert
			Assert.Equal(["a", "b"], result.AssertOk().Address?.Lines ?? []);
		}

		[Fact]
		public async Task Absent_Nested_Object_Is_Default()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>($"name={Rnd.Str}");

			// Assert
			// as in JSON: no address fields, so Address stays null
			Assert.Null(result.AssertOk().Address);
		}

		[Fact]
		public async Task Ignores_Unknown_Nested_Fields()
		{
			// Arrange
			var street = Rnd.Str;

			// Act
			var result = await Bind<OrderDto>($"address.{Rnd.Str}={Rnd.Str}&address.street={street}");

			// Assert
			Assert.Equal(street, result.AssertOk().Address?.Street);
		}

		[Fact]
		public async Task Ignores_Dotted_Name_On_Plain_Field()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>($"name.first={Rnd.Str}");

			// Assert
			// name is a string, so name.first is not one of its fields
			Assert.Null(result.AssertOk().Name);
		}

		[Fact]
		public async Task Invalid_Nested_Number_Names_Full_Field()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>("address.geo.lat=abc");

			// Assert
			AssertFailure(result, HttpKind.BadRequest, InvalidField, "address.geo.lat");
		}

		[Fact]
		public async Task Invalid_Nested_Checkbox_Names_Full_Field()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>("address.verified=yes");

			// Assert
			AssertFailure(result, HttpKind.BadRequest, InvalidField, "address.verified");
		}

		[Fact]
		public async Task Value_For_Object_Is_Invalid_Field()
		{
			// Arrange

			// Act
			var result = await Bind<OrderDto>($"address={Rnd.Str}");

			// Assert
			AssertFailure(result, HttpKind.BadRequest, InvalidField, "address");
		}
	}
}
