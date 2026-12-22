using System.Collections;
using System.Collections.Immutable;

using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// <see cref="EquatableArray{T}"/> のテストです。キャッシュの正しさは、この型の等価比較に依存します。
/// </summary>
public class EquatableArrayTests {
	/// <summary>
	/// 要素から配列を作成します。
	/// </summary>
	/// <param name="items">要素。</param>
	/// <returns>配列。</returns>
	private static EquatableArray<string> Create(params string[] items) {
		return new([.. items]);
	}

	/// <summary>
	/// 別のインスタンスでも、内容が同じなら等価でハッシュ値も一致することを検証します。
	/// </summary>
	[Fact]
	public void Equals_ShouldBeTrue_WhenContentsAreSame() {
		var left = Create("a", "b");
		var right = Create("a", "b");

		left.Equals(right).ShouldBeTrue();
		left.Equals((object)right).ShouldBeTrue();
		left.GetHashCode().ShouldBe(right.GetHashCode());
	}

	/// <summary>
	/// 要素・順序・要素数のいずれかが違えば等価でないことを検証します。
	/// </summary>
	/// <param name="items">比較対象の要素。</param>
	[Theory]
	[InlineData("a", "c")]
	[InlineData("b", "a")]
	[InlineData("a")]
	[InlineData("a", "b", "c")]
	[InlineData]
	public void Equals_ShouldBeFalse_WhenContentsDiffer(params string[] items) {
		Create("a", "b").Equals(Create(items)).ShouldBeFalse();
	}

	/// <summary>
	/// 別の型や <see langword="null"/> とは等価でないことを検証します。
	/// </summary>
	[Fact]
	public void Equals_ShouldBeFalse_WhenOtherTypeOrNull() {
		Create("a").Equals("a").ShouldBeFalse();
		Create("a").Equals(null).ShouldBeFalse();
	}

	/// <summary>
	/// 既定値が例外を出さず、空の配列と等価に扱われることを検証します。
	/// </summary>
	[Fact]
	public void Default_ShouldBehaveAsEmpty() {
		var value = default(EquatableArray<string>);

		value.Length.ShouldBe(0);
		value.ShouldBeEmpty();
		value.AsImmutableArray().ShouldBe(ImmutableArray<string>.Empty);
		value.Equals(EquatableArray<string>.Empty).ShouldBeTrue();
		value.GetHashCode().ShouldBe(EquatableArray<string>.Empty.GetHashCode());
	}

	/// <summary>
	/// ジェネリック版・非ジェネリック版のどちらでも、要素を順に列挙できることを検証します。
	/// </summary>
	[Fact]
	public void GetEnumerator_ShouldReturnItemsInOrder() {
		var array = Create("a", "b");

		array.ToArray().ShouldBe(["a", "b"]);

		var enumerator = ((IEnumerable)array).GetEnumerator();
		enumerator.MoveNext().ShouldBeTrue();
		enumerator.Current.ShouldBe("a");
		enumerator.MoveNext().ShouldBeTrue();
		enumerator.Current.ShouldBe("b");
		enumerator.MoveNext().ShouldBeFalse();
	}
}