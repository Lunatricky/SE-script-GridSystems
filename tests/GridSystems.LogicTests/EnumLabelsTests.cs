using System;
using System.Collections.Generic;
using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class EnumLabelsTests
    {
        [Fact]
        public void MainState_labels_are_nonempty_and_unique()
        {
            AssertNonemptyUniqueLabels(Enum.GetValues(typeof(MainState)), LabelMainState);
        }

        [Fact]
        public void AutoLandState_labels_are_nonempty_and_unique()
        {
            AssertNonemptyUniqueLabels(Enum.GetValues(typeof(AutoLandState)), LabelAutoLandState);
        }

        [Fact]
        public void Step_labels_are_nonempty_and_unique()
        {
            AssertNonemptyUniqueLabels(Enum.GetValues(typeof(Step)), LabelStep);
        }

        [Fact]
        public void Task_labels_are_nonempty_and_unique()
        {
            AssertNonemptyUniqueLabels(Enum.GetValues(typeof(Task)), LabelTask);
        }

        [Fact]
        public void TryState_accepts_every_MainState_label()
        {
            Array values = Enum.GetValues(typeof(MainState));
            for (int i = 0; i < values.Length; i++)
            {
                MainState expected = (MainState)values.GetValue(i);
                string label = EnumLabels.State(expected);
                MainState actual;
                Assert.True(EnumLabels.TryState(label, out actual));
                Assert.Equal(expected, actual);
            }
        }

        [Fact]
        public void TryLand_accepts_every_AutoLandState_label()
        {
            Array values = Enum.GetValues(typeof(AutoLandState));
            for (int i = 0; i < values.Length; i++)
            {
                AutoLandState expected = (AutoLandState)values.GetValue(i);
                string label = EnumLabels.Land(expected);
                AutoLandState actual;
                Assert.True(EnumLabels.TryLand(label, out actual));
                Assert.Equal(expected, actual);
            }
        }

        [Fact]
        public void TryStep_accepts_every_Step_label()
        {
            Array values = Enum.GetValues(typeof(Step));
            for (int i = 0; i < values.Length; i++)
            {
                Step expected = (Step)values.GetValue(i);
                string label = EnumLabels.StepName(expected);
                Step actual;
                Assert.True(EnumLabels.TryStep(label, out actual));
                Assert.Equal(expected, actual);
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("nope")]
        [InlineData("cruise")]
        public void TryState_rejects_unknown_text(string text)
        {
            MainState state;
            Assert.False(EnumLabels.TryState(text, out state));
            Assert.Equal(MainState.Idle, state);
        }

        [Theory]
        [InlineData("")]
        [InlineData("nope")]
        [InlineData("idle")]
        public void TryLand_rejects_unknown_text(string text)
        {
            AutoLandState state;
            Assert.False(EnumLabels.TryLand(text, out state));
            Assert.Equal(AutoLandState.Idle, state);
        }

        [Theory]
        [InlineData("")]
        [InlineData("nope")]
        [InlineData("toggle")]
        public void TryStep_rejects_unknown_text(string text)
        {
            Step step;
            Assert.False(EnumLabels.TryStep(text, out step));
            Assert.Equal(Step.Toggle, step);
        }

        [Fact]
        public void TryState_rejects_null()
        {
            MainState state = MainState.Abort;
            Assert.False(EnumLabels.TryState(null, out state));
            Assert.Equal(MainState.Idle, state);
        }

        [Fact]
        public void TryLand_rejects_null()
        {
            AutoLandState state = AutoLandState.Abort;
            Assert.False(EnumLabels.TryLand(null, out state));
            Assert.Equal(AutoLandState.Idle, state);
        }

        [Fact]
        public void TryStep_rejects_null()
        {
            Step step = Step.On;
            Assert.False(EnumLabels.TryStep(null, out step));
            Assert.Equal(Step.Toggle, step);
        }

        [Fact]
        public void MainState_values_are_contiguous_from_first_to_last()
        {
            AssertContiguous(typeof(MainState));
        }

        [Fact]
        public void AutoLandState_values_are_contiguous_from_first_to_last()
        {
            AssertContiguous(typeof(AutoLandState));
        }

        [Fact]
        public void Step_values_are_contiguous_from_first_to_last()
        {
            AssertContiguous(typeof(Step));
        }

        delegate string LabelOf(object value);

        static string LabelMainState(object value)
        {
            return EnumLabels.State((MainState)value);
        }

        static string LabelAutoLandState(object value)
        {
            return EnumLabels.Land((AutoLandState)value);
        }

        static string LabelStep(object value)
        {
            return EnumLabels.StepName((Step)value);
        }

        static string LabelTask(object value)
        {
            return EnumLabels.TaskName((Task)value);
        }

        static void AssertNonemptyUniqueLabels(Array values, LabelOf labelOf)
        {
            List<string> seen = new List<string>();
            for (int i = 0; i < values.Length; i++)
            {
                string label = labelOf(values.GetValue(i));
                Assert.False(string.IsNullOrEmpty(label));
                Assert.DoesNotContain(label, seen);
                seen.Add(label);
            }
        }

        static void AssertContiguous(Type enumType)
        {
            Array values = Enum.GetValues(enumType);
            Assert.True(values.Length > 0);
            int first = Convert.ToInt32(values.GetValue(0));
            int last = Convert.ToInt32(values.GetValue(values.Length - 1));
            Assert.Equal(values.Length, last - first + 1);
            for (int i = 0; i < values.Length; i++)
            {
                Assert.Equal(first + i, Convert.ToInt32(values.GetValue(i)));
            }
        }
    }
}
