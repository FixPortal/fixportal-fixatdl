using FixPortal.FixAtdl.Fix;
using FixPortal.FixAtdl.Model.Collections;
using FixPortal.FixAtdl.Model.Controls;
using FixPortal.FixAtdl.Model.Controls.Support;
using FixPortal.FixAtdl.Model.Elements;
using FixPortal.FixAtdl.Model.Elements.Support;
using FixPortal.FixAtdl.Model.Enumerations;
using FixPortal.FixAtdl.Model.Types;
using FixPortal.FixAtdl.Model.Types.Support;

namespace FixPortal.FixAtdl.Tests.Model.Controls;

/// <summary>
/// Round-trip symmetry between controls and their bound parameters: a value the library emits in
/// one direction must be accepted in the other, and a parameter refresh must not orphan state a
/// host already holds (R07, R12, R13, R15 of the 2026-09-12 adversarial review).
/// </summary>
public class ControlParameterRoundTripTests
{
    // R07 - a Boolean_t parameter writes its wire spelling into a text control; the control must
    // accept the same spelling back.
    [Theory]
    [InlineData("Y")]
    [InlineData("N")]
    public void Text_control_round_trips_the_default_boolean_wire_spelling(string wire)
    {
        var parameter = new Parameter_t<Boolean_t>("Flag") { WireValue = wire };
        var control = new TextField_t("tf");

        control.SetValueFromParameter(parameter);
        control.GetCurrentValue().Should().Be(wire);

        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be(wire);
    }

    [Fact]
    public void Text_control_round_trips_a_declared_boolean_wire_mapping()
    {
        var parameter = new Parameter_t<Boolean_t>("Flag");
        parameter.Value.TrueWireValue = "1";
        parameter.Value.FalseWireValue = "0";
        parameter.WireValue = "1";
        var control = new TextField_t("tf");

        control.SetValueFromParameter(parameter);
        control.GetCurrentValue().Should().Be("1");

        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be("1");
    }

    // Time-of-day text parses to the 0001-01-01 sentinel date. A date-bearing type has no date to
    // emit for it, so the control path rejects it as the wire path does and the earlier value
    // stays: a year-1 date must never reach the wire (judge-only hypothesis, adversarial review run
    // 20261007T101844Z-G4-runtime, whose recipe was a hidden field). The last rows are loose
    // spellings, which must not take the host's current date either.
    [Theory]
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "16:00:00")]
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "16:00")]
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "16:00:00.123")]
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "23:59:60")]
    [InlineData(typeof(UTCDateOnly_t), "20260601", "16:00:00")]
    [InlineData(typeof(LocalMktDate_t), "20260601", "16:00:00")]
    [InlineData(typeof(TZTimestamp_t), "20260601-12:00:00Z", "16:00:00")]
    [InlineData(typeof(TZTimestamp_t), "20260601-12:00:00Z", "16:00:00-05:00")]
    [InlineData(typeof(TZTimestamp_t), "20260601-12:00:00Z", "23:30:00-05:00")] // next day in UTC
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "4:00 PM")]
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "9:30:00")]
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "16:00:00z")]
    [InlineData(typeof(UTCDateOnly_t), "20260601", "4:00 PM")]
    [InlineData(typeof(LocalMktDate_t), "20260601", "4:00 PM")]
    [InlineData(typeof(TZTimestamp_t), "20260601-12:00:00Z", "4:00 PM")]
    [InlineData(typeof(TZTimestamp_t), "20260601-12:00:00Z", "11:00 PM -05:00")] // next day in UTC
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00", "Monday 4:00 PM")] // weekday of 0001-01-01
    [InlineData(typeof(UTCDateOnly_t), "20260601", "Monday 4:00 PM")]
    [InlineData(typeof(TZTimestamp_t), "20260601-12:00:00Z", "Monday 11:00 PM -05:00")]
    public void Text_control_time_of_day_is_rejected_by_a_date_bearing_parameter(Type type, string earlier, string text)
    {
        TextControlBase[] controls = [new TextField_t("tf"), new HiddenField_t("hf"), new Label_t("lb")];
        foreach (TextControlBase control in controls)
        {
            var parameter = NewParameter(type);
            parameter.WireValue = earlier;
            control.SetValue(text);

            parameter.SetValueFromControl(control).IsValid.Should().BeFalse();
            parameter.WireValue.Should().Be(earlier);

            var wire = () => parameter.WireValue = text;
            wire.Should().Throw<FixPortal.FixAtdl.Diagnostics.Exceptions.InvalidFieldValueException>();
        }
    }

    // The rejection is for text with no date. Dated text still converts, and so does a literal
    // 0001-01-01 date, which the wire accepts and which shares its date with the sentinel.
    [Theory]
    [InlineData(typeof(UTCTimestamp_t), "20260601-12:00:00")]
    [InlineData(typeof(UTCDateOnly_t), "20260601")]
    [InlineData(typeof(LocalMktDate_t), "20260601")]
    [InlineData(typeof(TZTimestamp_t), "20260601-12:00:00Z")]
    [InlineData(typeof(UTCTimestamp_t), "00010101-16:00:00")]
    [InlineData(typeof(UTCDateOnly_t), "00010101")]
    public void Text_control_dated_text_is_accepted_by_a_date_bearing_parameter(Type type, string text)
    {
        var parameter = NewParameter(type);
        var control = new TextField_t("tf");
        control.SetValue(text);

        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be(text);
    }

    // Loose text still converts where no date is needed or the text gives one: a time-only type
    // takes the time of day, and dated loose text keeps its date, a year-1 date included.
    [Theory]
    [InlineData(typeof(UTCTimeOnly_t), "4:00 PM", "16:00:00")]
    [InlineData(typeof(TZTimeOnly_t), "4:00 PM", "16:00:00Z")]
    [InlineData(typeof(UTCTimestamp_t), "2026-06-01T16:00:00", "20260601-16:00:00")]
    [InlineData(typeof(UTCTimestamp_t), "6/1/2026 4:00 PM", "20260601-16:00:00")]
    [InlineData(typeof(UTCTimestamp_t), "0001-01-01T16:00:00", "00010101-16:00:00")]
    public void Text_control_loose_text_is_accepted_when_it_needs_no_date_or_gives_one(
        Type type,
        string text,
        string expectedWire
    )
    {
        var parameter = NewParameter(type);
        var control = new TextField_t("tf");
        control.SetValue(text);

        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be(expectedWire);
    }

    [Fact]
    public void Clock_round_trips_a_year_one_date_loaded_from_the_wire()
    {
        var parameter = new Parameter_t<UTCDateOnly_t>("D") { WireValue = "00010101" };
        var control = new Clock_t("c");

        control.SetValueFromParameter(parameter);

        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be("00010101");
    }

    // A time-only type keeps taking time-of-day text. The last row is a type declared outside the
    // library, which can only be told apart by its format.
    [Theory]
    [InlineData(typeof(UTCTimeOnly_t), "16:00:00")]
    [InlineData(typeof(TZTimeOnly_t), "16:00:00Z")]
    [InlineData(typeof(ConsumerTimeOnly), "daily 16:00:00")]
    public void Text_control_time_of_day_is_accepted_by_a_time_only_parameter(Type type, string expectedWire)
    {
        var parameter = NewParameter(type);
        var control = new TextField_t("tf");
        control.SetValue("16:00:00");

        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be(expectedWire);
    }

    // A time-only type's bound applies by time of day, whatever date the bound text carries.
    [Fact]
    public void Dated_maximum_applies_by_time_of_day_to_a_time_only_type_declared_outside_the_library()
    {
        var parameter = new Parameter_t<ConsumerTimeOnly>("P");
        parameter.Value.MaxValueText = "20260601-17:00:00";
        var control = new TextField_t("tf");

        control.SetValue("16:00:00");
        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();

        control.SetValue("18:00:00");
        parameter.SetValueFromControl(control).IsValid.Should().BeFalse();
    }

    private static IParameter NewParameter(Type type) =>
        (IParameter)Activator.CreateInstance(typeof(Parameter_t<>).MakeGenericType(type), "P")!;

    // Stands in for a type declared outside the library. The quoted word in its format holds a
    // 'y' and a 'd' that are text, not a year or a day.
    internal sealed class ConsumerTimeOnly : DateTimeTypeBase
    {
        protected override string[] GetDateTimeFormatStrings() => ["'daily' HH:mm:ss"];

        protected override string GetHumanReadableTypeName() => "time";
    }

    [Theory]
    [InlineData("Y", true)]
    [InlineData("N", false)]
    public void ToBoolean_accepts_fix_spellings_for_a_non_boolean_target(string text, bool expected)
    {
        var control = new TextField_t("tf");
        control.SetValue(text);

        control.ToBoolean(Substitute.For<IParameter>()).Should().Be(expected);
    }

    // R12 - FIX initialisation must honour a Boolean_t parameter's declared wire mapping, not just
    // the Y/N defaults.
    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    public void Fix_init_decodes_a_declared_boolean_wire_mapping(string wire, bool expected)
    {
        var parameter = new Parameter_t<Boolean_t>("Flag");
        parameter.Value.TrueWireValue = "1";
        parameter.Value.FalseWireValue = "0";
        var control = new CheckBox_t("cb")
        {
            ParameterRef = parameter.Name,
            InitPolicy = InitPolicy_t.UseFixField,
            InitFixField = "FIX_Side",
        };
        var initial = Substitute.For<IInitialFixValueProvider>();
        initial.InputFixValues.Returns(new FixTagValuesCollection { { 54, wire } });

        control.LoadInitValue(new FixFieldValueProvider(initial, [parameter]));

        control.GetCurrentValue().Should().Be(expected);
        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be(wire);
    }

    [Theory]
    [InlineData("Y", true)]
    [InlineData("N", false)]
    public void Fix_init_still_decodes_the_default_boolean_wire_spelling(string wire, bool expected)
    {
        var parameter = new Parameter_t<Boolean_t>("Flag");
        var control = new CheckBox_t("cb")
        {
            ParameterRef = parameter.Name,
            InitPolicy = InitPolicy_t.UseFixField,
            InitFixField = "FIX_Side",
        };
        var initial = Substitute.For<IInitialFixValueProvider>();
        initial.InputFixValues.Returns(new FixTagValuesCollection { { 54, wire } });

        control.LoadInitValue(new FixFieldValueProvider(initial, [parameter]));

        control.GetCurrentValue().Should().Be(expected);
    }

    [Fact]
    public void Fix_init_falls_back_to_initvalue_for_an_unrecognised_boolean_wire_value()
    {
        var parameter = new Parameter_t<Boolean_t>("Flag");
        parameter.Value.TrueWireValue = "1";
        parameter.Value.FalseWireValue = "0";
        var control = new CheckBox_t("cb")
        {
            ParameterRef = parameter.Name,
            InitPolicy = InitPolicy_t.UseFixField,
            InitFixField = "FIX_Side",
            InitValue = true,
        };
        var initial = Substitute.For<IInitialFixValueProvider>();
        initial.InputFixValues.Returns(new FixTagValuesCollection { { 54, "X" } });

        control.LoadInitValue(new FixFieldValueProvider(initial, [parameter]));

        control.GetCurrentValue().Should().Be(true);
    }

    // R13 - an EditableDropDownList_t emits free text; a parameter refresh must reload it as the
    // non-enum value rather than failing the refresh.
    [Fact]
    public void Editable_drop_down_reloads_the_free_text_it_emitted()
    {
        var (parameter, control) = CreateEditable();
        control.SetValue(new EnumState(["e1"]) { NonEnumValue = "FreeText" });
        parameter.SetValueFromControl(control).IsValid.Should().BeTrue();
        parameter.WireValue.Should().Be("FreeText");

        var act = () => control.SetValueFromParameter(parameter);

        act.Should().NotThrow();
        ((EnumState)control.GetCurrentValue()).NonEnumValue.Should().Be("FreeText");
    }

    [Fact]
    public void Editable_drop_down_still_maps_a_recognised_wire_value_to_the_enum()
    {
        var (parameter, control) = CreateEditable();
        parameter.WireValue = "W1";

        control.SetValueFromParameter(parameter);

        var state = (EnumState)control.GetCurrentValue();
        state["e1"].Should().BeTrue();
        state.NonEnumValue.Should().BeNull();
    }

    // R15 - a parameter refresh updates the control's own EnumState in place, so a host holding the
    // instance across the refresh is not orphaned.
    [Fact]
    public void Parameter_refresh_updates_the_existing_enumstate_instance_in_place()
    {
        var parameter = new Parameter_t<MultipleStringValue_t>("Options");
        parameter.EnumPairs.Add(new EnumPair_t { EnumId = "a", WireValue = "aa" });
        parameter.EnumPairs.Add(new EnumPair_t { EnumId = "b", WireValue = "bb" });
        var control = new MultiSelectList_t("list");
        control.ListItems.Add(new ListItem_t { EnumId = "a", UiRep = "a" });
        control.ListItems.Add(new ListItem_t { EnumId = "b", UiRep = "b" });
        control.LoadInitValue(FixFieldValueProvider.Empty);
        var instance = (EnumState)control.GetCurrentValue();

        parameter.WireValue = "aa";
        control.SetValueFromParameter(parameter);

        ((EnumState)control.GetCurrentValue()).Should().BeSameAs(instance);
        instance["a"].Should().BeTrue();
        instance["b"].Should().BeFalse();
    }

    [Fact]
    public void Language_refresh_keeps_a_selection_when_the_enum_pair_wire_value_is_upper_case()
    {
        var parameter = new Parameter_t<Language_t>("Lang");
        parameter.EnumPairs.Add(new EnumPair_t { EnumId = "en", WireValue = "EN" });
        parameter.WireValue = "EN";
        parameter.WireValue.Should().Be("en");
        var control = new DropDownList_t("lang") { ParameterRef = "Lang" };
        control.ListItems.Add(new ListItem_t { EnumId = "en", UiRep = "English" });
        var strategy = new Strategy_t();
        var panel = new StrategyPanel_t(strategy);
        strategy.Parameters.Add(parameter);
        panel.Controls.Add(control);

        var act = () => strategy.Controls.UpdateValuesFromParameters(strategy.Parameters);

        act.Should().NotThrow();
        var state = (EnumState)control.GetCurrentValue();
        state["en"].Should().BeTrue();
    }

    private static (Parameter_t<String_t> Parameter, EditableDropDownList_t Control) CreateEditable()
    {
        var parameter = new Parameter_t<String_t>("TextParam");
        parameter.EnumPairs.Add(new EnumPair_t { EnumId = "e1", WireValue = "W1" });
        var control = new EditableDropDownList_t("edl");
        control.ListItems.Add(new ListItem_t { EnumId = "e1", UiRep = "One" });
        control.LoadInitValue(FixFieldValueProvider.Empty);
        return (parameter, control);
    }
}
