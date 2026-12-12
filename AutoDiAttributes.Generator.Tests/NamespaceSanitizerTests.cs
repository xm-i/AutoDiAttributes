using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// <see cref="NamespaceSanitizer"/> のテストです。
/// </summary>
public class NamespaceSanitizerTests {
	/// <summary>
	/// アセンブリ名が名前空間として有効な文字列に変換されることを検証します。
	/// </summary>
	/// <param name="input">アセンブリ名。</param>
	/// <param name="expected">期待する名前空間。</param>
	[Theory]
	[InlineData(null, "GeneratedDI")]
	[InlineData("", "GeneratedDI")]
	[InlineData("MyNamespace", "MyNamespace")]
	[InlineData("My.Namespace", "My.Namespace")]
	[InlineData("123Namespace", "_23Namespace")]
	[InlineData("My-Namespace", "My_Namespace")]
	[InlineData("My..Namespace", "My._Namespace")]
	[InlineData(".Namespace", "_Namespace")]
	[InlineData("Namespace.", "Namespace_")]
	[InlineData("_Namespace", "_Namespace")]
	[InlineData("My Namespace", "My_Namespace")]
	[InlineData("My#Namespace", "My_Namespace")]
	[InlineData("My.1App", "My._App")]
	[InlineData("My.class", "My.@class")]
	[InlineData("class", "@class")]
	[InlineData("namespace.My.int", "@namespace.My.@int")]
	[InlineData("My.var", "My.var")]
	public void SanitizeNamespace_ShouldReturnExpectedResult(string? input, string expected) {
		// Act
		var result = NamespaceSanitizer.SanitizeNamespace(input);

		// Assert
		result.ShouldBe(expected);
	}
}