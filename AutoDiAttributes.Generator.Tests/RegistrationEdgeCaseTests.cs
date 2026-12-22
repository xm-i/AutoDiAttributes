using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// 属性の書き方や型の宣言の境界ケースで、登録が正しく生成されることを検証するテストです。
/// </summary>
public class RegistrationEdgeCaseTests {
	/// <summary>
	/// DI 登録行の先頭部分です。
	/// </summary>
	private const string Ext = GeneratorTestHelper.ExtensionsPrefix;

	/// <summary>
	/// 名前空間 <c>N</c> に置いた宣言から、診断・コンパイルエラーなしに期待する登録行だけが生成されることを確認します。
	/// </summary>
	/// <param name="declarations">型の宣言。</param>
	/// <param name="expected">期待する登録行（<see cref="Ext"/> を除いた部分）。</param>
	private static void ShouldRegister(string declarations, params string[] expected) {
		var result = GeneratorTestHelper.Run($$"""
			using AutoDiAttributes;
			namespace N;
			{{declarations}}
			""");

		result.GeneratorDiagnostics.ShouldBeEmpty();
		result.CompilationErrors.ShouldBeEmpty();
		result.RegistrationLines.ShouldBe(expected.Select(e => Ext + e));
	}

	/// <summary>
	/// 属性の引数の書き方が違っても、同じ登録になることを検証します。
	/// </summary>
	/// <param name="arguments">属性の引数。</param>
	[Theory]
	[InlineData("InjectServiceLifetime.Singleton, typeof(IService)")]
	[InlineData("serviceType: typeof(IService), lifetime: InjectServiceLifetime.Singleton")]
	[InlineData("(InjectServiceLifetime)2, typeof(IService)")]
	[InlineData("Constants.Lifetime, typeof(IService)")]
	[InlineData("InjectServiceLifetime.Scoped + 1, typeof(N.IService)")]
	public void ShouldEvaluateArguments_RegardlessOfNotation(string arguments) {
		ShouldRegister(
			$$"""
			public static class Constants { public const InjectServiceLifetime Lifetime = InjectServiceLifetime.Singleton; }
			public interface IService {}
			[Inject({{arguments}})] public class Service : IService {}
			""",
			"AddSingleton<global::N.IService, global::N.Service>(services);");
	}

	/// <summary>
	/// 引数を省略したライフタイムの既定値 (0) が Transient として扱われることを検証します。
	/// </summary>
	[Fact]
	public void ShouldRegisterAsTransient_WhenLifetimeIsDefault() {
		ShouldRegister("[Inject(default)] public class Service {}", "AddTransient<global::N.Service, global::N.Service>(services);");
	}

	/// <summary>
	/// 1 つの属性リストに複数の属性を書いても、別の属性と混ぜても、すべて登録されることを検証します。
	/// </summary>
	[Fact]
	public void ShouldRegisterAll_WhenAttributesShareOneList() {
		ShouldRegister(
			"""
			public interface IService {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IService)), System.Serializable, Inject(InjectServiceLifetime.Singleton)]
			public class Service : IService {}
			""",
			"AddScoped<global::N.IService, global::N.Service>(services);",
			"AddSingleton<global::N.Service, global::N.Service>(services);");
	}

	/// <summary>
	/// 同じ内容の属性を重ねた場合、重複を除かずにそのまま登録することを検証します。
	/// </summary>
	[Fact]
	public void ShouldRegisterTwice_WhenAttributeIsDuplicated() {
		ShouldRegister(
			"[Inject(InjectServiceLifetime.Scoped)] [Inject(InjectServiceLifetime.Scoped)] public class Service {}",
			"AddScoped<global::N.Service, global::N.Service>(services);",
			"AddScoped<global::N.Service, global::N.Service>(services);");
	}

	/// <summary>
	/// 基底クラスに付けた属性が、派生クラスの登録として引き継がれないことを検証します。
	/// </summary>
	[Fact]
	public void ShouldNotRegisterDerivedClass_WhenOnlyBaseClassHasAttribute() {
		ShouldRegister(
			"[Inject(InjectServiceLifetime.Scoped)] public class Base {} public class Derived : Base {}",
			"AddScoped<global::N.Base, global::N.Base>(services);");
	}

	/// <summary>
	/// 直接ではなく、基底クラスや親インターフェイスを経由して実装しているサービス型を指定できることを検証します。
	/// </summary>
	[Fact]
	public void ShouldRegister_WhenServiceTypeIsImplementedIndirectly() {
		ShouldRegister(
			"""
			public interface IRoot {}
			public interface IChild : IRoot {}
			public class GrandParent : IChild {}
			public class Parent : GrandParent {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IRoot))]
			[Inject(InjectServiceLifetime.Scoped, typeof(GrandParent))]
			[Inject(InjectServiceLifetime.Scoped, typeof(object))]
			[Inject(InjectServiceLifetime.Scoped, typeof(Service))]
			public class Service : Parent {}
			""",
			"AddScoped<global::N.IRoot, global::N.Service>(services);",
			"AddScoped<global::N.GrandParent, global::N.Service>(services);",
			"AddScoped<object, global::N.Service>(services);",
			"AddScoped<global::N.Service, global::N.Service>(services);");
	}

	/// <summary>
	/// 生成コードからアクセスできるネストクラスを登録できることを検証します。
	/// </summary>
	/// <param name="accessibility">ネストクラスのアクセシビリティ。</param>
	[Theory]
	[InlineData("public")]
	[InlineData("internal")]
	[InlineData("protected internal")]
	public void ShouldRegisterNestedClass_WhenAccessible(string accessibility) {
		ShouldRegister(
			$$"""public class Outer { public interface IFoo { [Inject(InjectServiceLifetime.Scoped, typeof(IFoo))] {{accessibility}} class Inner : IFoo {} } }""",
			"AddScoped<global::N.Outer.IFoo, global::N.Outer.IFoo.Inner>(services);");
	}

	/// <summary>
	/// 非ジェネリックなクラスの内側にあるオープンジェネリックは、サービス型・実装型のどちらにも使えることを検証します。
	/// </summary>
	[Fact]
	public void ShouldRegisterOpenGeneric_WhenNestedInNonGenericClass() {
		ShouldRegister(
			"""
			public class Outer {
				public interface IRepository<T> {}
				[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<>))] internal class Repository<T> : IRepository<T> {}
			}
			""",
			"AddScoped(services, typeof(global::N.Outer.IRepository<>), typeof(global::N.Outer.Repository<>));");
	}

	/// <summary>
	/// 型名や名前空間が C# のキーワードや日本語でも、コンパイルできる登録になることを検証します。
	/// </summary>
	[Fact]
	public void ShouldEscapeIdentifiers_WhenNamesAreKeywordsOrNonAscii() {
		ShouldRegister(
			"""
			public interface @class {}
			[Inject(InjectServiceLifetime.Scoped, typeof(@class))] public class @event : @class {}
			[Inject(InjectServiceLifetime.Scoped)] public class 時計サービス {}
			""",
			"AddScoped<global::N.@class, global::N.@event>(services);",
			"AddScoped<global::N.時計サービス, global::N.時計サービス>(services);");
	}

	/// <summary>
	/// グローバル名前空間のクラスを登録できることを検証します。
	/// </summary>
	[Fact]
	public void ShouldRegister_WhenClassIsInGlobalNamespace() {
		var result = GeneratorTestHelper.Run("[AutoDiAttributes.Inject(AutoDiAttributes.InjectServiceLifetime.Scoped)] public class Service {}");

		result.CompilationErrors.ShouldBeEmpty();
		result.RegistrationLines.ShouldBe([$"{Ext}AddScoped<global::Service, global::Service>(services);"]);
	}

	/// <summary>
	/// 名前空間に <c>System</c> や <c>Microsoft</c> という名前を含んでいても、生成コードの型参照が壊れないことを検証します。
	/// </summary>
	[Fact]
	public void ShouldCompile_WhenUserNamespacesShadowFrameworkNamespaces() {
		var result = GeneratorTestHelper.Run(
			"""
			namespace My.App.System { public class Dummy {} }
			namespace My.App.Microsoft { public class IServiceCollection {} }
			namespace My.App { [global::AutoDiAttributes.Inject(global::AutoDiAttributes.InjectServiceLifetime.Scoped)] public class Service {} }
			""",
			assemblyName: "My.App");

		result.CompilationErrors.ShouldBeEmpty();
		result.RegistrationLines.ShouldBe([$"{Ext}AddScoped<global::My.App.Service, global::My.App.Service>(services);"]);
	}

	/// <summary>
	/// 別ファイルの global using で名前空間や別名を取り込んでいても、属性を検出できることを検証します。
	/// </summary>
	[Fact]
	public void ShouldDetectAttribute_WhenImportedByGlobalUsing() {
		var result = GeneratorTestHelper.Run(
			"""
			namespace N;
			[Inject(InjectServiceLifetime.Scoped)] public class A {}
			[Reg(InjectServiceLifetime.Scoped)] public class B {}
			""",
			additionalSources: "global using AutoDiAttributes; global using Reg = AutoDiAttributes.InjectAttribute;");

		result.CompilationErrors.ShouldBeEmpty();
		result.RegistrationLines.Length.ShouldBe(2);
	}

	/// <summary>
	/// 閉じたジェネリック型の型引数に、組み込み型・配列・null 許容値型・ネストしたジェネリックを使えることを検証します。
	/// </summary>
	/// <param name="argument">型引数。</param>
	/// <param name="expected">生成コードでの表記。</param>
	[Theory]
	[InlineData("string[]", "string[]")]
	[InlineData("int?", "int?")]
	[InlineData("(int Id, string Name)", "(int Id, string Name)")]
	[InlineData("System.Collections.Generic.List<System.Guid>", "global::System.Collections.Generic.List<global::System.Guid>")]
	public void ShouldRegisterClosedGeneric_WithVariousTypeArguments(string argument, string expected) {
		ShouldRegister(
			$$"""
			public interface IHandler<T> {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IHandler<{{argument}}>))] public class Handler : IHandler<{{argument}}> {}
			""",
			$"AddScoped<global::N.IHandler<{expected}>, global::N.Handler>(services);");
	}

	/// <summary>
	/// 同じ入力からは常に同じコードが生成されることを、多数のクラスで検証します。
	/// </summary>
	[Fact]
	public void ShouldBeDeterministic_WhenThereAreManyClasses() {
		var source = "using AutoDiAttributes; namespace N;\n"
			+ string.Join('\n', Enumerable.Range(0, 300).Select(i => $"[Inject(InjectServiceLifetime.Scoped)] public class Service{i} {{}}"));

		var first = GeneratorTestHelper.Run(source);
		var second = GeneratorTestHelper.Run(source);

		first.CompilationErrors.ShouldBeEmpty();
		first.RegistrationLines.ShouldBe(Enumerable.Range(0, 300).Select(i => $"{Ext}AddScoped<global::N.Service{i}, global::N.Service{i}>(services);"));
		second.GeneratedCode.ShouldBe(first.GeneratedCode);
	}

	/// <summary>
	/// 変性やタプル要素名の違いによって変換できるサービス型も、登録できることを検証します。
	/// </summary>
	/// <param name="declarations">型の宣言。</param>
	/// <param name="expected">期待する登録行（<see cref="Ext"/> を除いた部分）。</param>
	[Theory]
	[InlineData("public class Animal {} public class Dog : Animal {} public interface IHandler<in T> {} [Inject(InjectServiceLifetime.Scoped, typeof(IHandler<Dog>))] public class Handler : IHandler<Animal> {}", "AddScoped<global::N.IHandler<global::N.Dog>, global::N.Handler>(services);")]
	[InlineData("public interface ISource<out T> {} [Inject(InjectServiceLifetime.Scoped, typeof(ISource<object>))] public class Source : ISource<string> {}", "AddScoped<global::N.ISource<object>, global::N.Source>(services);")]
	[InlineData("public interface IStore<T> {} [Inject(InjectServiceLifetime.Scoped, typeof(IStore<(int, int)>))] public class Store : IStore<(int X, int Y)> {}", "AddScoped<global::N.IStore<(int, int)>, global::N.Store>(services);")]
	public void ShouldRegister_WhenServiceTypeIsConvertibleByVarianceOrIdentity(string declarations, string expected) {
		ShouldRegister(declarations, expected);
	}
}