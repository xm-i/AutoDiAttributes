using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// 編集時に、必要な場合だけ出力が再実行されることを検証するテストです。
/// </summary>
public class IncrementalCachingTests {
	/// <summary>
	/// 編集前のソースコードです。
	/// </summary>
	private const string Original = """
		using AutoDiAttributes;
		namespace N;
		public interface IService {}
		[Inject(InjectServiceLifetime.Scoped, typeof(IService))] public class Service : IService {}
		""";

	/// <summary>
	/// ソースコードを編集して再実行します。
	/// </summary>
	/// <param name="before">編集前のソースコード。</param>
	/// <param name="after">編集後のソースコード。</param>
	/// <returns>再実行の結果。</returns>
	private static GeneratorRunResult Rerun(string before, string after) {
		var first = GeneratorTestHelper.Run(before);
		var tree = first.InputCompilation.SyntaxTrees.Single();
		var edited = first.InputCompilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(after, path: tree.FilePath));
		return first.Driver.RunGenerators(edited).GetRunResult().Results.Single();
	}

	/// <summary>
	/// 出力ステップの実行理由を取得します。
	/// </summary>
	/// <param name="result">実行結果。</param>
	/// <returns>実行理由の一覧。</returns>
	private static List<IncrementalStepRunReason> OutputReasons(GeneratorRunResult result) {
		return [.. result.TrackedOutputSteps.SelectMany(s => s.Value).SelectMany(s => s.Outputs).Select(o => o.Reason)];
	}

	/// <summary>
	/// 同じファイルの中でも、登録内容に影響しない編集では出力が再実行されないことを検証します。
	/// </summary>
	/// <param name="oldText">置き換える文字列。</param>
	/// <param name="newText">置き換え後の文字列。</param>
	[Theory]
	[InlineData("namespace N;", "namespace N; // コメント\n\n")]
	[InlineData("class Service : IService {}", "class Service : IService { public void M() {} }")]
	[InlineData("InjectServiceLifetime.Scoped", "(InjectServiceLifetime)1")]
	public void ShouldNotRerunOutput_WhenRegistrationIsUnaffected(string oldText, string newText) {
		var reasons = OutputReasons(Rerun(Original, Original.Replace(oldText, newText, StringComparison.Ordinal)));

		reasons.ShouldNotBeEmpty();
		reasons.ShouldAllBe(r => r == IncrementalStepRunReason.Cached || r == IncrementalStepRunReason.Unchanged);
	}

	/// <summary>
	/// 登録内容が変わる編集では、生成コードが更新されることを検証します。
	/// </summary>
	/// <param name="oldText">置き換える文字列。</param>
	/// <param name="newText">置き換え後の文字列。</param>
	/// <param name="expected">生成コードに含まれるべき文字列。</param>
	[Theory]
	[InlineData("InjectServiceLifetime.Scoped", "InjectServiceLifetime.Singleton", "AddSingleton<global::N.IService, global::N.Service>")]
	[InlineData(", typeof(IService)", "", "AddScoped<global::N.Service, global::N.Service>")]
	[InlineData("namespace N;", "namespace M;", "AddScoped<global::M.IService, global::M.Service>")]
	public void ShouldUpdateOutput_WhenRegistrationChanges(string oldText, string newText, string expected) {
		var result = Rerun(Original, Original.Replace(oldText, newText, StringComparison.Ordinal));

		OutputReasons(result).ShouldContain(IncrementalStepRunReason.Modified);
		result.GeneratedSources.ShouldHaveSingleItem().SourceText.ToString().ShouldContain(expected);
	}

	/// <summary>
	/// 属性を削除すると登録が消え、誤りを直すと診断が消えることを検証します。
	/// </summary>
	[Fact]
	public void ShouldClearStaleResults_WhenSourceIsFixed() {
		var removed = Rerun(Original, Original.Replace("[Inject(InjectServiceLifetime.Scoped, typeof(IService))]", "", StringComparison.Ordinal));
		removed.GeneratedSources.ShouldHaveSingleItem().SourceText.ToString().ShouldNotContain("AddScoped");

		var broken = Original.Replace("class Service : IService", "class Service", StringComparison.Ordinal);
		GeneratorTestHelper.Run(broken).GeneratorDiagnostics.ShouldHaveSingleItem().Id.ShouldBe("ADI001");
		var repaired = Rerun(broken, Original);
		repaired.Diagnostics.ShouldBeEmpty();
		repaired.GeneratedSources.ShouldHaveSingleItem().SourceText.ToString().ShouldContain("AddScoped<global::N.IService, global::N.Service>");
	}

	/// <summary>
	/// キャンセル済みの場合、結果を返さずに <see cref="OperationCanceledException"/> で中断することを検証します。
	/// </summary>
	[Fact]
	public void ShouldThrow_WhenCancellationIsRequested() {
		var first = GeneratorTestHelper.Run(Original);
		// 同じコンパイルでは前回の結果が使われるため、属性の付いたクラスを追加して解析を発生させる
		var edited = first.InputCompilation.AddSyntaxTrees(
			CSharpSyntaxTree.ParseText("namespace N; [AutoDiAttributes.Inject(AutoDiAttributes.InjectServiceLifetime.Scoped)] public class Added {}"));

		Should.Throw<OperationCanceledException>(() => first.Driver.RunGenerators(edited, new CancellationToken(canceled: true)));
	}
}