// FP Enhancement: 2026-05-24 — modernised for net10 (file-scoped, nullable, FixPortal namespace).
#region Copyright (c) 2010-2011, Steve Wilkinson (author)
//
//   This software is released under the MIT License..
//
#endregion

using System.Globalization;
using System.Text.RegularExpressions;
using FixPortal.FixAtdl.Diagnostics;
using FixPortal.FixAtdl.Diagnostics.Exceptions;
using FixPortal.FixAtdl.Fix;
using FixPortal.FixAtdl.Model.Collections;
using FixPortal.FixAtdl.Model.Controls.Support;
using FixPortal.FixAtdl.Model.Elements.Support;
using FixPortal.FixAtdl.Resources;
using FixPortal.FixAtdl.Validation;

namespace FixPortal.FixAtdl.Model.Types.Support;

/// <summary>
/// Base class for all date and time related FIXatdl types (except MonthYear_t).
/// </summary>
public abstract partial class DateTimeTypeBase : AtdlValueType<DateTime>, IControlConvertible
{
    // TY1-G — MaxValue/MinValue are backed by fields whose setters also clear the corresponding
    // time-only slot, so a programmatic bound assignment cannot leave a stale _maxTimeOfDay/
    // _minTimeOfDay (written earlier via MaxValueText/MinValueText) applying alongside the new bound.
    private DateTime? _maxValue;
    private DateTime? _minValue;
    private string? _maxValueText;
    private string? _minValueText;

    /// <summary>
    /// Maximum value for this date/time type, i.e., the latest acceptable date/time.
    /// </summary>
    public DateTime? MaxValue
    {
        get => _maxValue;
        set
        {
            _maxValue = value;
            _maxValueText = null;
            _maxTimeOfDay = null;
            _maxTimeOfDayIsOffsetAnchored = false;
        }
    }

    /// <summary>
    /// Minimum value for this date/time type, i.e., the earliest acceptable date/time.
    /// </summary>
    public DateTime? MinValue
    {
        get => _minValue;
        set
        {
            _minValue = value;
            _minValueText = null;
            _minTimeOfDay = null;
            _minTimeOfDayIsOffsetAnchored = false;
        }
    }

    // C2 — time-only bound capture. A maxValue/minValue written as a bare time-of-day (HH:mm:ss[.fff])
    // is a time-of-day constraint, not a date+time one. The reflective parser routes the raw bound text
    // through MaxValueText/MinValueText; a time-only value is stored here (and compared on the time
    // component only), while a full datetime / date-only value continues to populate MaxValue/MinValue.
    private TimeOnly? _maxTimeOfDay;
    private TimeOnly? _minTimeOfDay;

    // A time-only bound carrying its own explicit offset suffix (the same base XML Schema "time" type
    // used for Clock initValue) is already UTC-anchored and needs no zone lookup; a bare bound with no
    // offset is market-local, per the spec's own worked example, and must be compared against the value
    // converted into the parameter's localMktTz zone (GetTimeOfDayForBounds). Tracked per-bound since
    // min and max can independently carry (or omit) an offset on the same parameter.
    private bool _maxTimeOfDayIsOffsetAnchored;
    private bool _minTimeOfDayIsOffsetAnchored;

    // The minutes group is optional: FixDateTimeFormat's "zz"-suffixed formats (FixTimeOnlyWithHourOffset
    // and friends) produce/accept a bare 2-digit hour offset (e.g. "-05"), which FixDateTime.Parse still
    // UTC-shifts via AdjustToUniversal - so it must count as offset-anchored too (Gitar finding on PR #120).
    [GeneratedRegex(@"(?:Z|[+-]\d{2}(?::?\d{2})?)$")]
    private static partial Regex TrailingOffsetPattern();

    /// <summary>
    /// Indicates whether this type represents a time-only value.
    /// </summary>
    /// <remarks>Read from the emission format (the first format string), so a type declared outside
    /// this assembly, which cannot override an internal member, is classified too. A format with no
    /// date part writes two dates alike; 400 days apart changes the year, month, day and weekday.</remarks>
    internal virtual bool IsTimeOnlyType =>
        GetDateTimeFormatStrings() is [var format, ..]
        && DateTime.UnixEpoch.ToString(format, CultureInfo.InvariantCulture)
            == DateTime.UnixEpoch.AddDays(400).ToString(format, CultureInfo.InvariantCulture);

    /// <summary>Deserialization-only round-trip of the raw <c>maxValue</c> attribute text, parsed with
    /// time-only awareness on set (C2). Assigning <see cref="MaxValue"/> directly clears this raw text.
    /// Not intended for programmatic use; set <see cref="MaxValue"/> directly for a full date+time bound.</summary>
    public string? MaxValueText
    {
        get => _maxValueText;
        set
        {
            if (value == null)
            {
                _maxValueText = null;
                MaxValue = null;
                return;
            }
            SetBound(value, isMax: true);
            _maxValueText = value;
        }
    }

    /// <summary>Deserialization-only round-trip of the raw <c>minValue</c> attribute text, parsed with
    /// time-only awareness on set (C2). Assigning <see cref="MinValue"/> directly clears this raw text.
    /// Not intended for programmatic use; set <see cref="MinValue"/> directly for a full date+time bound.</summary>
    public string? MinValueText
    {
        get => _minValueText;
        set
        {
            if (value == null)
            {
                _minValueText = null;
                MinValue = null;
                return;
            }
            SetBound(value, isMax: false);
            _minValueText = value;
        }
    }

    private void SetBound(string text, bool isMax)
    {
        // Bounds accept exact FIX formats only. The loose fallback (used when a user types a time)
        // would read "1:00 PM" onto the 0001-01-01 sentinel date, an absolute bound in year 1.
        FixDateTime.NormaliseLeapSecond(text, out bool wasLeapSecond);
        if (!FixDateTime.TryParseExactFix(text, out DateTime parsed))
        {
            throw ThrowHelper.New<InvalidFieldValueException>(this, ErrorMessages.InvalidDateOrTimeValue, text);
        }

        bool isTimeOnly = IsTimeOnlyType || FixDateTime.IsTimeOnlyText(text);

        // A leap second rolls to the next midnight. As a daily bound, TimeOnly.FromDateTime then drops
        // the day and the maximum collapses to 00:00. That is not a valid daily bound.
        if (isTimeOnly && wasLeapSecond)
        {
            throw ThrowHelper.New<InvalidFieldValueException>(this, ErrorMessages.InvalidDateOrTimeValue, text);
        }

        DateTime normalised = parsed.Kind == DateTimeKind.Local ? parsed.ToUniversalTime() : parsed;
        if (isTimeOnly)
        {
            TimeOnly timeOfDay = TimeOnly.FromDateTime(normalised);
            bool isOffsetAnchored = TrailingOffsetPattern().IsMatch(text.Trim());
            if (isMax)
            {
                _maxValue = null;
                _maxTimeOfDay = timeOfDay;
                _maxTimeOfDayIsOffsetAnchored = isOffsetAnchored;
            }
            else
            {
                _minValue = null;
                _minTimeOfDay = timeOfDay;
                _minTimeOfDayIsOffsetAnchored = isOffsetAnchored;
            }
        }
        else
        {
            if (isMax)
            {
                MaxValue = normalised;
            }
            else
            {
                MinValue = normalised;
            }
        }
    }

    #region AtdlReferenceType<string> Overrides

    /// <summary>
    /// Validates the supplied value in terms of the parameters constraints (e.g., MinValue, MaxValue, etc.).
    /// </summary>
    /// <param name="value">Value to validate, may be null in which case no validation is applied.</param>
    /// <param name="isRequired">Set to true to check that this parameter is non-null.</param>
    /// <returns>ValidationResult indicating whether the supplied value is valid.</returns>
    /// <remarks>DateTime.MaxValue (a date and time at the end of the year 9999) is used to indicate an invalid date or time.</remarks>
    protected override ValidationResult ValidateValue(DateTime? value, bool isRequired)
    {
        if (value != null)
        {
            if (value == DateTime.MaxValue)
            {
                return new ValidationResult(
                    ValidationResult.ResultType.Invalid,
                    ErrorMessages.InvalidDateOrTimeValueUnknown
                );
            }

            ValidationResult? boundViolation = CheckBounds((DateTime)value);
            if (boundViolation != null)
            {
                return boundViolation;
            }
        }
        else if (isRequired)
        {
            return new ValidationResult(
                ValidationResult.ResultType.Missing,
                ErrorMessages.NonOptionalParameterNotSupplied2
            );
        }

        return ValidationResult.ValidResult;
    }

    private ValidationResult? CheckBounds(DateTime value)
    {
        DateTime normalisedVal = NormaliseToUtc(value);

        return CheckDateTimeBounds(value, normalisedVal) ?? CheckTimeOfDayBounds(value, normalisedVal);
    }

    private ValidationResult? CheckDateTimeBounds(DateTime value, DateTime normalisedVal)
    {
        if (MaxValue != null && normalisedVal > NormaliseToUtc(MaxValue.Value))
        {
            return new ValidationResult(
                ValidationResult.ResultType.Invalid,
                ErrorMessages.MaxValueExceeded,
                value,
                MaxValue
            );
        }

        if (MinValue != null && normalisedVal < NormaliseToUtc(MinValue.Value))
        {
            return new ValidationResult(
                ValidationResult.ResultType.Invalid,
                ErrorMessages.MinValueNotMet,
                value,
                MinValue
            );
        }

        return null;
    }

    private ValidationResult? CheckTimeOfDayBounds(DateTime value, DateTime normalisedVal)
    {
        // No time-of-day bounds declared: nothing to check, and crucially no localMktTz zone
        // resolution to run. Resolving the zone unconditionally bricked every read/write of a
        // parameter whose localMktTz was bad, even with no bound declared (R08).
        if (_maxTimeOfDay == null && _minTimeOfDay == null)
        {
            return null;
        }

        // An offset-anchored bound already resolved itself to a UTC time-of-day when parsed - compare it
        // against the value's own UTC time-of-day, not the zone-local one, or the two would be compared
        // in different frames (the "conflicting timezone annotation" case). Each of min/max is anchored
        // independently, so the two comparisons may legitimately use different frames on the same value.
        TimeOnly zoneTimeOfDay = GetTimeOfDayForBounds(normalisedVal);
        TimeOnly utcTimeOfDay = TimeOnly.FromDateTime(normalisedVal);

        if (_maxTimeOfDay != null)
        {
            TimeOnly valueTimeOfDay = _maxTimeOfDayIsOffsetAnchored ? utcTimeOfDay : zoneTimeOfDay;
            if (valueTimeOfDay > _maxTimeOfDay)
            {
                return new ValidationResult(
                    ValidationResult.ResultType.Invalid,
                    ErrorMessages.MaxValueExceeded,
                    value,
                    _maxTimeOfDay
                );
            }
        }

        if (_minTimeOfDay != null)
        {
            TimeOnly valueTimeOfDay = _minTimeOfDayIsOffsetAnchored ? utcTimeOfDay : zoneTimeOfDay;
            if (valueTimeOfDay < _minTimeOfDay)
            {
                return new ValidationResult(
                    ValidationResult.ResultType.Invalid,
                    ErrorMessages.MinValueNotMet,
                    value,
                    _minTimeOfDay
                );
            }
        }

        return null;
    }

    internal virtual TimeOnly GetTimeOfDayForBounds(DateTime utcValue)
    {
        return TimeOnly.FromDateTime(utcValue);
    }

    private static DateTime NormaliseToUtc(DateTime dt)
    {
        if (dt.Kind == DateTimeKind.Local)
        {
            return dt.ToUniversalTime();
        }
        if (dt.Kind == DateTimeKind.Unspecified)
        {
            return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }
        return dt;
    }

    /// <summary>
    /// Converts the supplied value from string format (as might be used on the FIX wire) into the type of the type
    /// parameter for this type.
    /// </summary>
    /// <param name="value">Type to convert from string, cannot be null.</param>
    /// <returns>Value converted from a string if the conversion succeeded; otherwise an exception is thrown.</returns>
    protected override DateTime? ConvertFromWireValueFormat(string value)
    {
        // AtdlValueType.SetWireValue maps the '{NULL}' sentinel to null before this method runs; a
        // direct C# null means the same "clear this field". An empty string is not a clear (empty
        // FIX fields are invalid) and still falls through to throw.
        if (value is null)
        {
            return null;
        }

        // A literal ":60" seconds field is a declared UTC leap second - legal per the UTCTimestamp_t
        // spec but unrepresentable in a DateTime. Normalise it for parsing, then roll forward one
        // second, matching the const/control paths (FixDateTime). Excess fraction digits truncate to
        // tick precision the same way FixDateTime.TryParse handles them.
        string parseValue = FixDateTime.NormaliseLeapSecond(value, out bool wasLeapSecond);
        parseValue = FixDateTime.TruncateExcessFraction(parseValue);

        string[] formats = GetDateTimeFormatStrings();

        bool parsed = DateTime.TryParseExact(
            parseValue,
            formats,
            CultureInfo.InvariantCulture,
            WireParseStyles,
            out DateTime result
        );

        if (parsed && wasLeapSecond)
        {
            // A leap second at the last representable instant cannot roll forward; reject the value
            // rather than throw from AddSeconds.
            parsed = result <= DateTime.MaxValue.AddSeconds(-1);
            if (parsed)
            {
                result = result.AddSeconds(1);
            }
        }

        return parsed
            ? result
            : throw ThrowHelper.New<InvalidCastException>(this, ErrorMessages.InvalidDateOrTimeValue, value);
    }

    /// <summary>
    /// <see cref="DateTimeStyles"/> applied when parsing a wire value. The default preserves the
    /// parsed text as-is (whitespace tolerated). Timezone-bearing types override this to normalise
    /// an explicit offset to UTC so that round-trip output is canonical and host-offset-independent.
    /// Date-only / local types deliberately do NOT adjust, so they must not change this.
    /// </summary>
    protected virtual DateTimeStyles WireParseStyles => DateTimeStyles.AllowWhiteSpaces;

    /// <summary>
    /// Converts the supplied value to a string, as might be used on the FIX wire.
    /// </summary>
    /// <param name="value">Value to convert, may be null.</param>
    /// <returns>If input value is not null, returns value converted to a string; null otherwise.</returns>
    protected override string? ConvertToWireValueFormat(DateTime? value)
    {
        string format = GetDateTimeFormatStrings()[0];

        return value?.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Converts the supplied value to the type parameter type (DateTime?) for this class.
    /// </summary>
    /// <param name="hostParameter"><see cref="IParameter"/> that hosts this value.</param>
    /// <param name="value">Value to convert, may be null.</param>
    /// <returns>If input value is not null, returns value converted to T?; null otherwise.</returns>
    /// <remarks>Used when setting a parameter value from a control (or anything else that
    /// implements <see cref="IParameterConvertible"/>).</remarks>
    protected override DateTime? ConvertToNativeType(IParameter hostParameter, IParameterConvertible value)
    {
        DateTime? converted = value.ToDateTime(hostParameter, CultureInfo.InvariantCulture);

        // Text with no date, in a FIX time-of-day format or a looser one such as "4:00 PM", arrives
        // on the 0001-01-01 sentinel date (FixDateTime.TryParse). A date-bearing type would emit
        // that date, so reject it, as the wire path already does.
        // The text test lets a literal 0001-01-01 date through, which the wire accepts.
        if (
            converted?.Date == DateTime.MinValue
            && !IsTimeOnlyType
            && value.ToString(hostParameter) is { } text
            && FixDateTime.IsDateLessText(text, CultureInfo.InvariantCulture)
        )
        {
            throw ThrowHelper.New<InvalidCastException>(this, ErrorMessages.InvalidDateOrTimeValue, text);
        }

        return converted;
    }

    /// <summary>
    /// Rejects a time-of-day constant for a date-bearing type. A <c>constValue</c> with no date
    /// parses to the 0001-01-01 sentinel date, and a date-bearing type would emit that date.
    /// </summary>
    /// <param name="value">Constant supplied by the caller, may be null.</param>
    /// <returns>The constant to store.</returns>
    protected override DateTime? NormalizeAssignedConstValue(DateTime? value)
    {
        // shortcut: only the parsed value reaches this setter, so a literal 0001-01-01 constant is
        // rejected too; carry the constValue text, as MaxValueText does, if year-1 constants ever matter.
        if (value?.Date == DateTime.MinValue && !IsTimeOnlyType)
        {
            throw ThrowHelper.New<InvalidFieldValueException>(
                this,
                ErrorMessages.InvalidDateOrTimeValue,
                value.Value.ToString("s", CultureInfo.InvariantCulture)
            );
        }

        return value;
    }

    #endregion

    #region IControlConvertible Members

    /// <summary>
    /// Converts the value of this instance to an equivalent nullable boolean value.
    /// </summary>
    /// <returns>One of true, false or null which is equivalent to the value of this instance.</returns>
    public bool? ToBoolean()
    {
        throw UnsupportedConversion(ConstValue ?? _value, "Boolean");
    }

    /// <summary>
    /// Converts the value of this instance to an equivalent string value using the specified culture-specific formatting information.
    /// </summary>
    /// <param name="provider">An <see cref="IFormatProvider"/> interface implementation that supplies culture-specific formatting information.</param>
    /// <returns>A string value equivalent to the value of this instance.  May be null.</returns>
    public string? ToString(IFormatProvider? provider)
    {
        DateTime? value = ConstValue ?? _value;

        return ConvertToWireValueFormat(value);
    }

    /// <summary>
    /// Converts the value of this instance to an equivalent nullable decimal value using the specified culture-specific formatting information.
    /// </summary>
    /// <returns>A nullable decimal equivalent to the value of this instance.</returns>
    public decimal? ToDecimal()
    {
        throw UnsupportedConversion(ConstValue ?? _value, "Decimal");
    }

    /// <summary>
    /// Converts the value of this instance to an equivalent nullable DateTime value using the specified culture-specific formatting information.
    /// </summary>
    /// <returns>A nullable DateTime equivalent to the value of this instance.</returns>
    public DateTime? ToDateTime()
    {
        return ConstValue ?? _value;
    }

    /// <summary>
    /// Converts the value of this instance to an equivalent EnumState value.
    /// </summary>
    /// <returns>A valid EnumState, assuming the source value can be correctly converted.</returns>
    /// <remarks>This method converts the enum value to a string, looks up the EnumID from the supplied
    /// EnumPairCollection and then returns a new EnumState.  This method may be a little slow for
    /// very large enumerations.</remarks>
    public EnumState ToEnumState(EnumPairCollection enumPairs)
    {
        throw UnsupportedConversion(ConstValue ?? _value, "Enumerated Type");
    }

    #endregion

    /// <summary>
    /// Gets the DateTime format strings to use when converting this date/time to a FIX string and vice versa.
    /// </summary>
    /// <returns>Format strings suitable when calling DateTime.ToString().  At least one format string will be
    /// returned.</returns>
    /// <remarks>When converting from DateTime to string, the first member of the returned array is used.  When
    /// converting from string to DateTime, every member of the array is supplied to
    /// <see cref="DateTime.TryParseExact(string, string[], IFormatProvider, DateTimeStyles, out DateTime)"/>,
    /// which tries them in turn — the formats are not dispatched by string length.</remarks>
    protected abstract string[] GetDateTimeFormatStrings();
}
