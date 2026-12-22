using System.Reflection;

using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// 公開 API である <see cref="InjectAttribute"/> のテストです。
/// </summary>
public class InjectAttributeTests {
	/// <summary>
	/// サービス型を省略すると <see cref="InjectAttribute.ServiceType"/> が <see langword="null"/> になることを検証します。
	/// </summary>
	/// <param name="lifetime">ライフタイム。</param>
	[Theory]
	[InlineData(InjectServiceLifetime.Transient)]
	[InlineData(InjectServiceLifetime.Scoped)]
	[InlineData(InjectServiceLifetime.Singleton)]
	public void Constructor_ShouldSetLifetime(InjectServiceLifetime lifetime) {
		var attribute = new InjectAttribute(lifetime);

		attribute.Lifetime.ShouldBe(lifetime);
		attribute.ServiceType.ShouldBeNull();
	}

	/// <summary>
	/// 指定したサービス型を取得できることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_ShouldSetServiceType() {
		var attribute = new InjectAttribute(InjectServiceLifetime.Scoped, typeof(IDisposable));

		attribute.Lifetime.ShouldBe(InjectServiceLifetime.Scoped);
		attribute.ServiceType.ShouldBe(typeof(IDisposable));
	}

	/// <summary>
	/// クラスだけに、複数付与できる属性であることを検証します。
	/// </summary>
	[Fact]
	public void AttributeUsage_ShouldAllowMultipleOnClassOnly() {
		var usage = typeof(InjectAttribute).GetCustomAttribute<AttributeUsageAttribute>().ShouldNotBeNull();

		usage.ValidOn.ShouldBe(AttributeTargets.Class);
		usage.AllowMultiple.ShouldBeTrue();
	}

	/// <summary>
	/// コンパイル済みの利用者のコードに値が埋め込まれるため、列挙値が変わっていないことを検証します。
	/// </summary>
	[Fact]
	public void InjectServiceLifetime_ShouldKeepValues() {
		((int)InjectServiceLifetime.Transient).ShouldBe(0);
		((int)InjectServiceLifetime.Scoped).ShouldBe(1);
		((int)InjectServiceLifetime.Singleton).ShouldBe(2);
	}
}