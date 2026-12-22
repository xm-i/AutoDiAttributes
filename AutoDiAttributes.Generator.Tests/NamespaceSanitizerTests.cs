using Microsoft.CodeAnalysis.CSharp;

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

	/// <summary>
	/// ドットだけ・空白だけ・記号だけ・サロゲートペアなど、通常ありえない名前も有効な識別子になることを検証します。
	/// </summary>
	/// <param name="input">アセンブリ名。</param>
	/// <param name="expected">期待する名前空間。</param>
	[Theory]
	[InlineData(".", "_")]
	[InlineData("...", "_._")]
	[InlineData("a...b", "a._.b")]
	[InlineData(" ", "_")]
	[InlineData("日本語.アプリ", "日本語.アプリ")]
	[InlineData("App😀", "App__")]
	[InlineData("App.class.", "App.class_")]
	[InlineData("Class", "Class")]
	public void SanitizeNamespace_ShouldHandleUnusualNames(string input, string expected) {
		NamespaceSanitizer.SanitizeNamespace(input).ShouldBe(expected);
	}

	/// <summary>
	/// 予約語・文脈キーワードのすべてで、名前空間として構文エラーにならないことを検証します。
	/// </summary>
	[Fact]
	public void SanitizeNamespace_ShouldBeValid_ForEveryKeyword() {
		foreach (var kind in SyntaxFacts.GetKeywordKinds()) {
			var keyword = SyntaxFacts.GetText(kind);
			ShouldBeValidNamespace($"{keyword}.App.{keyword}");
		}
	}

	/// <summary>
	/// 記号・数字・ドット・キーワードを無作為に組み合わせた名前でも、構文エラーにならないことを検証します。
	/// </summary>
	[Fact]
	public void SanitizeNamespace_ShouldBeValid_ForRandomNames() {
		string[] parts = [".", "-", " ", "1", "_", "@", "class", "int", "App", "é", "あ", "\u0301", "\u200d", "+", "\\", "\"", "\n", "{", "/*", "😀"];
		// 失敗を再現できるように、乱数のシードを固定する
		var random = new Random(20261222);
		for (var i = 0; i < 2000; i++) {
			ShouldBeValidNamespace(string.Concat(Enumerable.Range(0, random.Next(1, 7)).Select(_ => parts[random.Next(parts.Length)])));
		}
	}

	/// <summary>
	/// 変換結果が、構文エラーのない名前空間の宣言になることを確認します。
	/// </summary>
	/// <param name="assemblyName">アセンブリ名。</param>
	private static void ShouldBeValidNamespace(string assemblyName) {
		var ns = NamespaceSanitizer.SanitizeNamespace(assemblyName);
		var tree = CSharpSyntaxTree.ParseText($"namespace {ns} {{ }}");
		tree.GetDiagnostics().ShouldBeEmpty($"'{assemblyName}' -> '{ns}'");
	}
}