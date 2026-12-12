using System.Collections;
using System.Collections.Immutable;

namespace AutoDiAttributes.Generator;

/// <summary>
/// 要素の値で等価比較できる <see cref="ImmutableArray{T}"/> のラッパーです。
/// </summary>
/// <remarks>
/// <see cref="ImmutableArray{T}"/> は参照比較になるため、そのままパイプラインに流すと
/// Incremental Generator のキャッシュが効きません。モデルに配列を持たせる場合はこの型を使います。
/// </remarks>
/// <typeparam name="T">要素の型。</typeparam>
internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IEnumerable<T>
	where T : IEquatable<T> {
	/// <summary>
	/// 空の配列です。
	/// </summary>
	public static readonly EquatableArray<T> Empty = new(ImmutableArray<T>.Empty);

	private readonly ImmutableArray<T> _array;

	/// <summary>
	/// 指定した配列をラップします。
	/// </summary>
	/// <param name="array">ラップする配列。</param>
	public EquatableArray(ImmutableArray<T> array) {
		this._array = array;
	}

	/// <summary>
	/// ラップしている配列を取得します。既定値の場合は空配列を返します。
	/// </summary>
	public ImmutableArray<T> AsImmutableArray() {
		return this._array.IsDefault ? ImmutableArray<T>.Empty : this._array;
	}

	/// <summary>
	/// 要素数を取得します。
	/// </summary>
	public int Length {
		get {
			return this.AsImmutableArray().Length;
		}
	}

	/// <summary>
	/// 要素を順に比較して等価か判定します。
	/// </summary>
	/// <param name="other">比較対象。</param>
	/// <returns>すべての要素が等しければ <see langword="true"/>。</returns>
	public bool Equals(EquatableArray<T> other) {
		return this.AsImmutableArray().AsSpan().SequenceEqual(other.AsImmutableArray().AsSpan());
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj) {
		return obj is EquatableArray<T> other && this.Equals(other);
	}

	/// <inheritdoc/>
	public override int GetHashCode() {
		var hash = 17;
		foreach (var item in this.AsImmutableArray()) {
			hash = unchecked((hash * 31) + item.GetHashCode());
		}
		return hash;
	}

	/// <inheritdoc/>
	public IEnumerator<T> GetEnumerator() {
		return ((IEnumerable<T>)this.AsImmutableArray()).GetEnumerator();
	}

	/// <inheritdoc/>
	IEnumerator IEnumerable.GetEnumerator() {
		return this.GetEnumerator();
	}
}