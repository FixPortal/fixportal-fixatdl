using System.Globalization;
using FixPortal.FixAtdl.Diagnostics.Exceptions;
using FixPortal.FixAtdl.Fix;
using FixPortal.FixAtdl.Model.Controls;
using FixPortal.FixAtdl.Model.Elements;
using FixPortal.FixAtdl.Model.Elements.Support;
using FixPortal.FixAtdl.Model.Enumerations;
using FixPortal.FixAtdl.Model.Types;
using FixPortal.FixAtdl.Model.Types.Support;
using FixPortal.FixAtdl.Utility;

namespace FixPortal.FixAtdl.Tests.Model.Types;

/// <summary>
/// Characterizes the wire-format round-trips for all FIXatdl date/time types.
/// Wire format constants are from FixDateTimeFormat: "yyyyMMdd-HH:mm:ss", "HH:mm:ss",
/// "yyyyMMdd", "HH:mm:ssK", "yyyyMMdd-HH:mm:ssK".
/// </summary>
public class DateTimeTypeTests
{
    // ──────────────────────────────────────────────────────────────────────────
    // UTCTimestamp_t  format: yyyyMMdd-HH:mm:ss  (primary)
    //                         yyyyMMdd-HH:mm:ss.fff  (milliseconds)
    // ──────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("20260101-09:30:00")]
    [InlineData("20261231-23:59:59")]
    public void UTCTimestamp_t_round_trips_whole_second_wire_value(string wire)
    {
        var p = new Parameter_t<UTCTimestamp_t>("Ts") { WireValue = wire };
        p.WireValue.Should().Be(wire);
    }

    [Fact]
    public void UTCTimestamp_t_round_trips_millisecond_wire_value()
    {
        // MS-aware round-tripping: milliseconds are preserved when present.
        var p = new Parameter_t<UTCTimestamp_t>("Ts") { WireValue = "20260101-09:30:00.123" };
        p.WireValue.Should().Be("20260101-09:30:00.123");
    }

    [Fact]
    public void UTCTimestamp_t_truncates_fraction_to_emission_milliseconds_on_entry()
    {
        // Entry keeps the precision emission can round-trip (.fff). Tick-precision storage emitted
        // .123, which the same minimum would then reject.
        var p = new Parameter_t<UTCTimestamp_t>("Ts") { WireValue = "20260601-09:30:00.123456789" };

        var value = p.GetCurrentValue().Should().BeOfType<DateTime>().Which;
        value.Should().Be(new DateTime(2026, 6, 1, 9, 30, 0, 123, DateTimeKind.Utc));
        value.Kind.Should().Be(DateTimeKind.Utc);
        p.WireValue.Should().Be("20260601-09:30:00.123");
    }

    [Fact]
    public void UTCTimestamp_t_rejects_a_sub_millisecond_input_that_emits_below_its_minimum()
    {
        var p = new Parameter_t<UTCTimestamp_t>("Ts");
        p.Value.MinValueText = "08:00:00.123456789";

        var act = () => p.WireValue = "20260601-08:00:00.1234568";

        act.Should().Throw<InvalidFieldValueException>();
        p.IsSet.Should().BeFalse();
    }

    [Fact]
    public void UTCTimestamp_t_control_entry_truncates_to_milliseconds()
    {
        var p = new Parameter_t<UTCTimestamp_t>("Ts");
        var control = new TextField_t("c_Ts");
        control.SetValue("20260601-09:30:00.123456789");

        p.SetValueFromControl(control).IsValid.Should().BeTrue();

        p.GetCurrentValue().Should().Be(new DateTime(2026, 6, 1, 9, 30, 0, 123, DateTimeKind.Utc));
        p.WireValue.Should().Be("20260601-09:30:00.123");
    }

    [Fact]
    public void UTCTimeOnly_t_wire_and_control_entry_truncate_to_milliseconds()
    {
        var wired = new Parameter_t<UTCTimeOnly_t>("Wired") { WireValue = "09:30:00.1234568" };
        wired.GetCurrentValue().Should().Be(new DateTime(1, 1, 1, 9, 30, 0, 123, DateTimeKind.Utc));
        wired.WireValue.Should().Be("09:30:00.123");

        var fromControl = new Parameter_t<UTCTimeOnly_t>("FromControl");
        var control = new TextField_t("c_Time");
        control.SetValue("09:30:00.1234568");
        fromControl.SetValueFromControl(control).IsValid.Should().BeTrue();

        fromControl.GetCurrentValue().Should().Be(wired.GetCurrentValue());
        fromControl.WireValue.Should().Be("09:30:00.123");
    }

    [Fact]
    public void Leap_second_midnight_set_through_a_control_equals_wire_midnight()
    {
        var strategy = new Strategy_t();
        var fromControl = new Parameter_t<UTCTimeOnly_t>("FromControl");
        var fromWire = new Parameter_t<UTCTimeOnly_t>("FromWire") { WireValue = "00:00:00" };
        strategy.Parameters.Add(fromControl);
        strategy.Parameters.Add(fromWire);
        var control = new TextField_t("c_Leap");
        control.SetValue("23:59:60");
        fromControl.SetValueFromControl(control).IsValid.Should().BeTrue();

        var edit = new Edit_t<IParameter>
        {
            Field = "FromControl",
            Field2 = "FromWire",
            Operator = Operator_t.Equal,
        };
        ((IResolvable<Strategy_t, IParameter>)edit).Resolve(strategy, strategy.Parameters);

        edit.Evaluate();

        edit.CurrentState.Should().BeTrue();
        fromControl.GetCurrentValue().Should().Be(fromWire.GetCurrentValue());
    }

    [Fact]
    public void UTCTimeOnly_t_round_trips_millisecond_wire_value()
    {
        // MS-aware round-tripping: milliseconds are preserved when present.
        var p = new Parameter_t<UTCTimeOnly_t>("T") { WireValue = "09:30:00.123" };
        p.WireValue.Should().Be("09:30:00.123");
    }

    [Fact]
    public void UTCTimestamp_t_rejects_invalid_wire_value()
    {
        var p = new Parameter_t<UTCTimestamp_t>("Ts");
        var act = () => p.WireValue = "notadate";
        act.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    [Fact]
    public void UTCTimestamp_t_GetCurrentValue_returns_non_null_DateTime()
    {
        // NOTE: UTC wire parse now uses AssumeUniversal | AdjustToUniversal, so the parsed
        // DateTime always carries Kind=Utc — no longer host-dependent.
        // This test pins both the wire round-trip and the canonical Kind=Utc contract.
        var p = new Parameter_t<UTCTimestamp_t>("Ts") { WireValue = "20260101-09:30:00" };
        var value = p.GetCurrentValue();
        value.Should().BeOfType<DateTime>().Which.Kind.Should().Be(DateTimeKind.Utc);
        p.WireValue.Should().Be("20260101-09:30:00");
    }

    // ──────────────────────────────────────────────────────────────────────────
    // UTCTimeOnly_t  format: HH:mm:ss
    // ──────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("09:30:00")]
    [InlineData("23:59:59")]
    [InlineData("00:00:00")]
    public void UTCTimeOnly_t_round_trips_valid_wire_value(string wire)
    {
        var p = new Parameter_t<UTCTimeOnly_t>("T") { WireValue = wire };
        p.WireValue.Should().Be(wire);
    }

    [Fact]
    public void UTCTimeOnly_t_rejects_invalid_wire_value()
    {
        var p = new Parameter_t<UTCTimeOnly_t>("T");
        var act = () => p.WireValue = "notatime";
        act.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    [Fact]
    public void UTCTimeOnly_t_normalises_time_only_values_to_a_stable_date()
    {
        var p = new Parameter_t<UTCTimeOnly_t>("T") { WireValue = "09:30:00" };

        var value = p.GetCurrentValue();

        value.Should().BeOfType<DateTime>().Which.Date.Should().Be(new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    // ──────────────────────────────────────────────────────────────────────────
    // UTCDateOnly_t  format: yyyyMMdd
    // ──────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("20260101")]
    [InlineData("20261231")]
    public void UTCDateOnly_t_round_trips_valid_wire_value(string wire)
    {
        var p = new Parameter_t<UTCDateOnly_t>("D") { WireValue = wire };
        p.WireValue.Should().Be(wire);
    }

    [Fact]
    public void UTCDateOnly_t_rejects_invalid_wire_value()
    {
        var p = new Parameter_t<UTCDateOnly_t>("D");
        var act = () => p.WireValue = "2026-01-01";
        act.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    // ──────────────────────────────────────────────────────────────────────────
    // TZTimeOnly_t  format: HH:mm:ssK
    // NOTE: WireParseStyles = AssumeUniversal | AdjustToUniversal normalises the stored instant to
    // UTC, but emission round-trips the ORIGINAL wire representation — offset included — while the
    // instant is unchanged (TZTimeOnly_t._originalWireValue). Only a programmatically-set value is
    // emitted canonical UTC ('Z').
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void TZTimeOnly_t_round_trips_UTC_Z_suffix()
    {
        var p = new Parameter_t<TZTimeOnly_t>("T") { WireValue = "09:30:00Z" };
        p.WireValue.Should().Be("09:30:00Z");
    }

    [Fact]
    public void TZTimeOnly_t_round_trips_original_offset()
    {
        var p = new Parameter_t<TZTimeOnly_t>("T") { WireValue = "02:39:00-05:00" };
        p.WireValue.Should().Be("02:39:00-05:00");

        // CR12: the stored instant is the UTC normalization of the offset wall time, Kind pinned.
        var value = ((DateTime?)p.GetCurrentValue()).Value;
        value.Should().Be(new DateTime(1, 1, 1, 7, 39, 0, DateTimeKind.Utc));
        value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void TZTimeOnly_t_accepts_documented_optional_seconds_and_bare_hour_offsets()
    {
        var p = new Parameter_t<TZTimeOnly_t>("T") { WireValue = "15:39+08" };

        p.WireValue.Should().Be("15:39+08");
        ((DateTime?)p.GetCurrentValue()).Value.Date.Should().Be(new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void TZTimeOnly_t_accepts_fractional_seconds_with_offsets()
    {
        var p = new Parameter_t<TZTimeOnly_t>("T") { WireValue = "13:09:00.123456+05:30" };

        p.WireValue.Should().Be("13:09:00.123456+05:30");
    }

    [Fact]
    public void TZTimeOnly_t_accepts_whole_second_bare_hour_offsets()
    {
        var p = new Parameter_t<TZTimeOnly_t>("T") { WireValue = "02:39:00-05" };

        p.WireValue.Should().Be("02:39:00-05");
    }

    [Fact]
    public void TZTimeOnly_t_rejects_truly_invalid_wire_value()
    {
        // NOTE: The 'K' specifier in "HH:mm:ssK" is OPTIONAL — "09:30:00" without a
        // timezone suffix is accepted by TryParseExact (treated as local/no-offset).
        // Only a completely unparseable string triggers rejection.
        var p = new Parameter_t<TZTimeOnly_t>("T");
        var act = () => p.WireValue = "notatime";
        act.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    // ──────────────────────────────────────────────────────────────────────────
    // TZTimestamp_t  format: yyyyMMdd-HH:mm:ssK
    // NOTE: same contract as TZTimeOnly_t — instant stored as UTC, original offset round-tripped.
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void TZTimestamp_t_round_trips_UTC_Z_suffix()
    {
        var p = new Parameter_t<TZTimestamp_t>("Ts") { WireValue = "20060901-07:39:00Z" };
        p.WireValue.Should().Be("20060901-07:39:00Z");
    }

    [Fact]
    public void TZTimestamp_t_round_trips_original_offset()
    {
        var p = new Parameter_t<TZTimestamp_t>("Ts") { WireValue = "20060901-02:39:00-05:00" };
        p.WireValue.Should().Be("20060901-02:39:00-05:00");

        // CR12: the stored instant is the UTC normalization of the offset wall time, Kind pinned.
        var value = ((DateTime?)p.GetCurrentValue()).Value;
        value.Should().Be(new DateTime(2006, 9, 1, 7, 39, 0, DateTimeKind.Utc));
        value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void TZTimestamp_t_accepts_documented_bare_hour_offsets()
    {
        var p = new Parameter_t<TZTimestamp_t>("Ts") { WireValue = "20060901-15:39+08" };

        p.WireValue.Should().Be("20060901-15:39+08");
    }

    [Fact]
    public void TZTimestamp_t_accepts_fractional_seconds_with_offsets()
    {
        var p = new Parameter_t<TZTimestamp_t>("Ts") { WireValue = "20060901-13:09:00.123456+05:30" };

        p.WireValue.Should().Be("20060901-13:09:00.123456+05:30");
    }

    [Fact]
    public void TZTimestamp_t_accepts_whole_second_bare_hour_offsets()
    {
        var p = new Parameter_t<TZTimestamp_t>("Ts") { WireValue = "20060901-02:39:00-05" };

        p.WireValue.Should().Be("20060901-02:39:00-05");
    }

    [Fact]
    public void TZTimestamp_t_rejects_truly_invalid_wire_value()
    {
        // NOTE: The 'K' specifier in "yyyyMMdd-HH:mm:ssK" is OPTIONAL — a value without
        // a timezone suffix is accepted by TryParseExact (treated as local/no-offset).
        // Only a completely unparseable string triggers rejection.
        var p = new Parameter_t<TZTimestamp_t>("Ts");
        var act = () => p.WireValue = "notadatetime";
        act.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    // A rejected wire assignment leaves the earlier value in place, so that value must still
    // re-emit in its original spelling, and the next accepted value must replace it (judge-only
    // hypothesis, adversarial review run 20261007T101844Z-N4-model-support). The assignment goes
    // to the type because Parameter_t.WireValue refuses the null row before the type sees it.
    [Theory]
    [InlineData("20060901-08:00:00", null, "20060901-04:39:00-05:00")] // above MaxValue
    [InlineData(null, "20060901-07:00:00", "20060901-01:39:00-05:00")] // below MinValue
    [InlineData("08:00:00", null, "20060901-04:39:00-05:00")] // above a time-of-day maximum
    [InlineData(null, null, null)] // a required parameter refuses a clear
    public void TZTimestamp_t_keeps_the_original_offset_after_a_rejected_wire_assignment(
        string? max,
        string? min,
        string? rejected
    )
    {
        var p = new Parameter_t<TZTimestamp_t>("Ts") { Use = Use_t.Required };
        p.Value.MaxValueText = max;
        p.Value.MinValueText = min;
        p.WireValue = "20060901-02:39:00-05:00";

        var act = () => p.Value.SetWireValue(p, rejected!);

        act.Should().Throw<InvalidFieldValueException>();
        p.WireValue.Should().Be("20060901-02:39:00-05:00");

        p.WireValue = "20060901-03:00:00-04:00";
        p.WireValue.Should().Be("20060901-03:00:00-04:00");
    }

    [Theory]
    [InlineData("08:00:00", null, "04:39:00-05:00")] // above MaxValue
    [InlineData(null, "07:00:00", "01:39:00-05:00")] // below MinValue
    [InlineData(null, null, null)] // a required parameter refuses a clear
    public void TZTimeOnly_t_keeps_the_original_offset_after_a_rejected_wire_assignment(
        string? max,
        string? min,
        string? rejected
    )
    {
        var p = new Parameter_t<TZTimeOnly_t>("T") { Use = Use_t.Required };
        p.Value.MaxValueText = max;
        p.Value.MinValueText = min;
        p.WireValue = "02:39:00-05:00";

        var act = () => p.Value.SetWireValue(p, rejected!);

        act.Should().Throw<InvalidFieldValueException>();
        p.WireValue.Should().Be("02:39:00-05:00");

        p.WireValue = "03:00:00-04:00";
        p.WireValue.Should().Be("03:00:00-04:00");
    }

    // A time-of-day constValue parses to the 0001-01-01 sentinel date. A date-bearing type would
    // emit that date, so the assignment is refused, and the message shows the date. A time-only
    // type keeps it. The last row is a time-only type declared outside the library.
    [Theory]
    [InlineData(typeof(UTCTimestamp_t), false)]
    [InlineData(typeof(UTCDateOnly_t), false)]
    [InlineData(typeof(LocalMktDate_t), false)]
    [InlineData(typeof(TZTimestamp_t), false)]
    [InlineData(typeof(UTCTimeOnly_t), true)]
    [InlineData(typeof(TZTimeOnly_t), true)]
    [InlineData(typeof(Controls.ControlParameterRoundTripTests.ConsumerTimeOnly), true)]
    public void Time_of_day_constValue_is_kept_only_by_a_time_only_type(Type type, bool kept)
    {
        var value = (DateTimeTypeBase)Activator.CreateInstance(type)!;
        DateTime timeOfDay = FixDateTime.Parse("16:00:00", CultureInfo.InvariantCulture);

        var act = () => value.ConstValue = timeOfDay;

        if (kept)
        {
            act.Should().NotThrow();
            value.ConstValue.Should().Be(timeOfDay);
        }
        else
        {
            act.Should().Throw<InvalidFieldValueException>().WithMessage("*'0001-01-01T16:00:00'*");
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // LocalMktDate_t  format: yyyyMMdd (no UTC adjustment)
    // ──────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("20260101")]
    [InlineData("20261231")]
    public void LocalMktDate_t_round_trips_valid_wire_value(string wire)
    {
        var p = new Parameter_t<LocalMktDate_t>("D") { WireValue = wire };
        p.WireValue.Should().Be(wire);
    }

    [Fact]
    public void LocalMktDate_t_rejects_invalid_wire_value()
    {
        var p = new Parameter_t<LocalMktDate_t>("D");
        var act = () => p.WireValue = "baddate";
        act.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    [Fact]
    public void DateTimeTypeBase_SetBound_clears_alternative_slots()
    {
        var param = new Parameter_t<UTCTimestamp_t>("Ts");

        // 1. Set time-only bound
        param.Value.MaxValueText = "12:00:00";
        param.Value.MaxValue.Should().BeNull();

        // 2. Set datetime bound
        param.Value.MaxValueText = "20260602-15:00:00";
        param.Value.MaxValue.Should().NotBeNull();

        // Check validation of 13:00:00 on that date (valid because 13:00:00 < 15:00:00, and 12:00:00 time-only is cleared)
        var actValid = () => param.WireValue = "20260602-13:00:00";
        actValid.Should().NotThrow();

        // 3. Set time-only bound again, check that datetime bound is cleared
        param.Value.MaxValueText = "12:00:00";
        param.Value.MaxValue.Should().BeNull();

        // Now 13:00:00 should fail because 13:00:00 > 12:00:00 (time-only bound)
        var actInvalid = () => param.WireValue = "20260602-13:00:00";
        actInvalid.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    [Fact]
    public void DateTimeTypeBase_MaxValue_setter_clears_time_only_slot()
    {
        var param = new Parameter_t<UTCTimestamp_t>("Ts");

        // Time-only bound first (populates the _maxTimeOfDay slot), then a programmatic
        // full date+time MaxValue. The setter must clear the stale time-only slot, otherwise
        // 13:00:00 would be rejected by the leftover 12:00:00 time-of-day bound.
        param.Value.MaxValueText = "12:00:00";
        param.Value.MaxValue = new DateTime(2026, 6, 2, 15, 0, 0, DateTimeKind.Utc);

        var actValid = () => param.WireValue = "20260602-13:00:00";
        actValid.Should().NotThrow();

        // The full date+time bound itself is still enforced.
        var actInvalid = () => param.WireValue = "20260602-16:00:00";
        actInvalid.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    [Fact]
    public void DateTimeTypeBase_MinValue_setter_clears_time_only_slot()
    {
        var param = new Parameter_t<UTCTimestamp_t>("Ts");

        // Symmetric minimum case: 08:00:00 on the following day satisfies the 09:00 date+time
        // minimum but would be rejected by a stale 12:00:00 time-of-day minimum.
        param.Value.MinValueText = "12:00:00";
        param.Value.MinValue = new DateTime(2026, 6, 2, 9, 0, 0, DateTimeKind.Utc);

        var actValid = () => param.WireValue = "20260603-08:00:00";
        actValid.Should().NotThrow();

        var actInvalid = () => param.WireValue = "20260602-08:00:00";
        actInvalid.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }

    [Fact]
    public void DateTimeTypeBase_direct_bound_assignment_clears_stale_raw_text()
    {
        var param = new Parameter_t<UTCTimestamp_t>("Ts");
        param.Value.MaxValueText = "12:00:00";

        param.Value.MaxValue = new DateTime(2026, 6, 2, 15, 0, 0, DateTimeKind.Utc);

        param.Value.MaxValueText.Should().BeNull();
    }

    [Fact]
    public void DateTimeTypeBase_SetBound_handles_offset_bearing_and_minute_only_bounds()
    {
        var param = new Parameter_t<UTCTimeOnly_t>("T");

        // 1. Set offset-bearing bound "12:00:00+01:00" -> which is 11:00:00 UTC.
        param.Value.MaxValueText = "12:00:00+01:00";

        // 10:30:00 UTC should succeed (10:30:00 < 11:00:00)
        var act1 = () => param.WireValue = "10:30:00";
        act1.Should().NotThrow();

        // 11:30:00 UTC should throw (11:30:00 > 11:00:00)
        var act2 = () => param.WireValue = "11:30:00";
        act2.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();

        // 2. Set minute-only bound "12:30"
        param.Value.MaxValueText = "12:30";

        // 12:00:00 UTC should succeed
        var act3 = () => param.WireValue = "12:00:00";
        act3.Should().NotThrow();

        // 13:00:00 UTC should throw
        var act4 = () => param.WireValue = "13:00:00";
        act4.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
    }
}
