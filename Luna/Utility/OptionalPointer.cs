namespace Luna;

/// <summary> Factory methods for optional pointers. </summary>
public static unsafe class OptionalPointer
{
    /// <summary> Create a pointer from a value. </summary>
    /// <param name="pointer"> The value. </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OptionalPointer<T> Create<T>(T* pointer) where T : unmanaged
        => new(pointer);

    /// <summary> Create a pointer from a value. </summary>
    /// <param name="pointer"> The value. </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OptionalPointer<nint> Create<T>(T** pointer) where T : unmanaged
        => new(pointer);

    /// <summary> Create a pointer from a value. </summary>
    /// <param name="pointer"> The value. </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OptionalPointer<T> Create<T>(ref T pointer) where T : unmanaged
        => new(Unsafe.AsPointer(ref pointer));

    /// <summary> Create a pointer from a value. </summary>
    /// <param name="pointer"> The value. </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OptionalPointer<byte> Create(void* pointer)
        => new(pointer);

    /// <summary> Create a pointer to pointers from a value. </summary>
    /// <param name="pointer"> The value. </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OptionalPointer<nint> CreatePointer(void* pointer)
        => new(pointer);

    /// <summary> Create a pointer from a value. </summary>
    /// <param name="pointer"> The value. </param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OptionalPointer<byte> Create(nint pointer)
        => new(pointer);
}

/// <summary> An optional pointer type that distinguishes between 'null' and 'no pointer'. </summary>
/// <typeparam name="T"> The type pointed to. </typeparam>
public readonly unsafe struct OptionalPointer<T> : IEquatable<OptionalPointer<T>>, IEquatable<nint>,
    IEqualityOperators<OptionalPointer<T>, OptionalPointer<T>, bool>
    where T : unmanaged
{
    private readonly T* _value;

    /// <summary> Whether the pointer has a value. </summary>
    public readonly bool HasValue;

    /// <summary> The value, if one is set. Throws otherwise. </summary>
    public T* Value
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get { return HasValue ? _value : throw new InvalidOperationException("The nullable pointer has no value."); }
    }

    /// <summary> An unset pointer. </summary>
    public static readonly OptionalPointer<T> NoPointer = new();

    /// <summary> The null pointer. </summary>
    public static readonly OptionalPointer<T> Null = new(null);

    /// <summary> Create a pointer from a value. </summary>
    /// <param name="value"> The value. </param>
    public OptionalPointer(T* value)
    {
        _value   = value;
        HasValue = true;
    }

    /// <summary> Create a pointer from a value. </summary>
    /// <param name="value"> The value. </param>
    public OptionalPointer(nint value)
    {
        _value   = (T*)value;
        HasValue = true;
    }

    /// <summary> Create a pointer from a value. </summary>
    /// <param name="value"> The value. </param>
    public OptionalPointer(void* value)
    {
        _value   = (T*)value;
        HasValue = true;
    }

    /// <summary> Get the value of this pointer or <c>null</c> if it has no value. </summary>
    public T* GetValueOrDefault()
        => _value;

    /// <summary> Get the value of this pointer or <paramref name="defaultValue"/> if it has no value. </summary>
    public T* GetValueOrDefault(T* defaultValue)
        => HasValue ? _value : defaultValue;

    /// <inheritdoc/>
    public bool Equals(OptionalPointer<T> other)
        => HasValue == other.HasValue && (!HasValue || _value == other._value);

    /// <inheritdoc/>
    public bool Equals(nint other)
        => HasValue && (nint)_value == other;

    /// <inheritdoc cref="Equals(nint)"/>
    public bool Equals(void* other)
        => HasValue && _value == other;

    /// <inheritdoc/>
    public override bool Equals(object? other)
    {
        if (!HasValue)
            return other is null;

        return other switch
        {
            null                   => !HasValue,
            nint value             => Equals(value),
            OptionalPointer<T> opt => Equals(opt),
            _                      => false,
        };
    }

    /// <inheritdoc/>
    public override int GetHashCode()
        => HasValue ? ((nint)_value).GetHashCode() : 0;

    /// <inheritdoc/>
    public override string ToString()
        => HasValue ? ((nint)_value).ToString() : string.Empty;

    public static implicit operator OptionalPointer<T>(T* pointer)
        => new(pointer);

    public static explicit operator OptionalPointer<T>(nint pointer)
        => new(pointer);

    public static explicit operator T*(OptionalPointer<T> pointer)
        => pointer._value;

    public static explicit operator nint(OptionalPointer<T> pointer)
        => (nint)pointer._value;

    public static bool operator ==(OptionalPointer<T> left, OptionalPointer<T> right)
        => left.Equals(right);

    public static bool operator !=(OptionalPointer<T> left, OptionalPointer<T> right)
        => !left.Equals(right);

    public static bool operator ==(OptionalPointer<T> left, nint right)
        => left.Equals(right);

    public static bool operator !=(OptionalPointer<T> left, nint right)
        => !left.Equals(right);

    public static bool operator ==(OptionalPointer<T> left, void* right)
        => left.Equals(right);

    public static bool operator !=(OptionalPointer<T> left, void* right)
        => !left.Equals(right);

    public static bool operator ==(nint left, OptionalPointer<T> right)
        => right.Equals(left);

    public static bool operator !=(nint left, OptionalPointer<T> right)
        => !right.Equals(left);

    public static bool operator ==(void* left, OptionalPointer<T> right)
        => right.Equals(left);

    public static bool operator !=(void* left, OptionalPointer<T> right)
        => !right.Equals(left);
}
