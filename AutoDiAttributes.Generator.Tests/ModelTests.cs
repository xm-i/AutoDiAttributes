using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// ジェネレーター内部のモデルと、公開している属性ライブラリとの整合性を検証するテストです。
/// </summary>
public class ModelTests {
	/// <summary>
	/// 手作業で同期している 2 つのライフタイム列挙型が、名前も値も一致していることを検証します。
	/// </summary>
	[Fact]
	public void Lifetime_ShouldMatchPublicEnum() {
		Enum.GetValues<Lifetime>().Select(v => (v.ToString(), (int)v))
			.ShouldBe(Enum.GetValues<InjectServiceLifetime>().Select(v => (v.ToString(), (int)v)));
	}

	/// <summary>
	/// ソース上の位置を変換して戻しても、ファイル・範囲・行が保たれることを検証します。
	/// </summary>
	[Fact]
	public void LocationInfo_ShouldRoundTrip() {
		var tree = CSharpSyntaxTree.ParseText("class A {}\nclass B {}", path: "Test.cs");
		var original = tree.GetRoot().ChildNodes().Last().GetLocation();

		var restored = LocationInfo.From(original).ShouldNotBeNull().ToLocation();

		restored.SourceSpan.ShouldBe(original.SourceSpan);
		restored.GetLineSpan().Path.ShouldBe("Test.cs");
		restored.GetLineSpan().Span.ShouldBe(original.GetLineSpan().Span);
	}

	/// <summary>
	/// ソース上にない位置は <see langword="null"/> になることを検証します。
	/// </summary>
	[Fact]
	public void LocationInfo_ShouldBeNull_WhenLocationIsNotInSource() {
		LocationInfo.From(null).ShouldBeNull();
		LocationInfo.From(Location.None).ShouldBeNull();
	}

	/// <summary>
	/// 位置のない診断も、メッセージの引数を埋め込んで作成できることを検証します。
	/// </summary>
	[Fact]
	public void DiagnosticInfo_ShouldCreateDiagnostic_WithoutLocation() {
		var diagnostic = new DiagnosticInfo(DiagnosticDescriptors.Inaccessible, null, new(["N.Service"])).ToDiagnostic();

		diagnostic.Id.ShouldBe("ADI004");
		diagnostic.Location.ShouldBe(Location.None);
		diagnostic.GetMessage().ShouldContain("'N.Service'");
	}

	/// <summary>
	/// 内容が同じ診断情報は等価になり、引数が違えば等価でないことを検証します。
	/// </summary>
	[Fact]
	public void DiagnosticInfo_ShouldCompareByValue() {
		var info = new DiagnosticInfo(DiagnosticDescriptors.Inaccessible, null, new(["A"]));

		info.ShouldBe(new DiagnosticInfo(DiagnosticDescriptors.Inaccessible, null, new(["A"])));
		info.ShouldNotBe(new DiagnosticInfo(DiagnosticDescriptors.Inaccessible, null, new(["B"])));
	}
}