// Click to call (CRM-3c, docs/specs/click-to-call.md, sections 4 and 11.1): what is dialled for a stored number, the dial prefix, the words of
// the menu items and a patient's numbers in one order. Synthetic 555-01xx numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	[TestClass]
	public class CallNumberTests {
		[TestMethod]
		public void Parse_TheTableOfSection4() {
			AssertParsed("(555)555-0123",CallKind.Home,"5555550123","","95555550123");
			AssertParsed("555-0123 x45",CallKind.Home,"5550123","45","95550123");
			AssertParsed("Hm:(555)555-0123",CallKind.Other,"5555550123","","95555550123");
			AssertParsed("+1 555 555 0123",CallKind.Other,"+15555550123","","+15555550123");
			AssertParsed("555-0123 (mom)",CallKind.Home,"5550123","","95550123");
			Assert.IsFalse(CallNumber.Parse("call after 5").IsValid);
			Assert.AreEqual(CallNumberProblem.TooFewDigits,CallNumber.Parse("0123").Problem);
			AssertParsed("204",CallKind.Extension,"204","","204");
		}

		private static void AssertParsed(string text,CallKind kind,string digits,string extension,string digitsWithPrefix9) {
			CallNumber callNumber=CallNumber.Parse(text,kind);
			Assert.IsTrue(callNumber.IsValid,text);
			Assert.AreEqual(digits,callNumber.Digits,text);
			Assert.AreEqual(extension,callNumber.Extension,text);
			Assert.AreEqual(digitsWithPrefix9,CallNumber.ApplyPrefix(callNumber.Digits,"9",kind),text);
		}

		[TestMethod]
		public void Parse_EveryExtensionForm() {
			foreach(string text in new[] { "(555)555-0123 x45","(555)555-0123 X45","(555)555-0123x45","(555)555-0123 ext 45","(555)555-0123 Ext. 45",
				"(555)555-0123 extension 45","(555)555-0123 #45","(555)555-0123 EXTENSION45" })
			{
				CallNumber callNumber=CallNumber.Parse(text);
				Assert.IsTrue(callNumber.IsValid,text);
				Assert.AreEqual("5555550123",callNumber.Digits,text);
				Assert.AreEqual("45",callNumber.Extension,text);
				Assert.AreEqual("(555)555-0123 ext. 45",callNumber.DisplayText,text);
			}
			Assert.AreEqual("12345678",CallNumber.Parse("555-0123 x12345678").Extension,"8 digits");
			Assert.IsFalse(CallNumber.Parse("555-0123 x123456789").IsValid,"9 digits are not an extension: the rest is not a number");
		}

		[TestMethod]
		public void Parse_RefusesRatherThanGuesses() {
			Assert.AreEqual(CallNumberProblem.Empty,CallNumber.Parse("").Problem);
			Assert.AreEqual(CallNumberProblem.Empty,CallNumber.Parse(null).Problem);
			Assert.AreEqual(CallNumberProblem.NotANumber,CallNumber.Parse("555-01a23").Problem,"a letter inside");
			Assert.AreEqual(CallNumberProblem.TwoNumbers,CallNumber.Parse("555-0123 555-0199").Problem);
			Assert.AreEqual(CallNumberProblem.TwoNumbers,CallNumber.Parse("555-0123 or 555-0199").Problem);
			Assert.AreEqual(CallNumberProblem.TwoNumbers,CallNumber.Parse("555-0123/555-0199").Problem);
			Assert.AreEqual(CallNumberProblem.TooFewDigits,CallNumber.Parse("555-012").Problem,"6 digits");
			Assert.AreEqual(CallNumberProblem.TooManyDigits,CallNumber.Parse("5555550123012345").Problem,"16 digits");
			Assert.IsTrue(CallNumber.Parse("555555012301234").IsValid,"15 digits");
			Assert.AreEqual(CallNumberProblem.NotANumber,CallNumber.Parse("Phone 555-0123").Problem,"a word before it that is not a label");
			Assert.AreEqual(CallNumberProblem.TooLong,CallNumber.Parse(new string('5',101)).Problem);
			Assert.IsFalse(CallNumber.Parse("2",CallKind.Extension).IsValid,"an extension has 2 to 6 digits");
			Assert.IsFalse(CallNumber.Parse("1234567",CallKind.Extension).IsValid);
			Assert.IsFalse(CallNumber.Parse("20a",CallKind.Extension).IsValid);
		}

		[TestMethod]
		public void Parse_LabelsAndNotes() {
			Assert.AreEqual("5555550176",CallNumber.Parse("Cell:(555)555-0176").Digits);
			Assert.AreEqual("5555550110",CallNumber.Parse("Example Dental Insurance\r\nPh: (555)555-0110").Digits,"the past due report's two lines");
			Assert.AreEqual("(555)555-0123",CallNumber.Parse("Hm:(555)555-0123").DisplayText,"the label is not shown");
			Assert.AreEqual("555-0123",CallNumber.Parse("555-0123 (mom)").DisplayText,"the note is not shown");
		}

		[TestMethod]
		public void Prefix_ValidAndApplied() {
			Assert.IsTrue(CallNumber.IsValidPrefix(""));
			Assert.IsTrue(CallNumber.IsValidPrefix("9"));
			Assert.IsTrue(CallNumber.IsValidPrefix("*72#1234"));
			Assert.IsFalse(CallNumber.IsValidPrefix("123456789"),"at most 8 (the API's limit)");
			Assert.IsFalse(CallNumber.IsValidPrefix("9,"));
			Assert.IsFalse(CallNumber.IsValidPrefix(null));
			Assert.AreEqual("5555550123",CallNumber.ApplyPrefix("5555550123","9a",CallKind.Home),"a prefix that is not valid is never applied");
			Assert.AreEqual("+15555550123",CallNumber.ApplyPrefix("+15555550123","9",CallKind.Home),"a number with + is dialled as stored");
			Assert.AreEqual("204",CallNumber.ApplyPrefix("204","9",CallKind.Extension),"an internal extension gets no prefix");
		}

		[TestMethod]
		public void Words_OfTheMenuItems() {
			Assert.AreEqual("Call Home (555)555-0123",new CallTarget(CallKind.Home,"(555)555-0123").MenuText);
			Assert.AreEqual("Call Emergency contact (555)555-0199 ext. 7",new CallTarget(CallKind.EmergencyContact,"(555)555-0199 x7").MenuText);
			Assert.AreEqual("Call (555)555-0110",new CallTarget(CallKind.Carrier,"(555)555-0110").MenuText);
			Assert.AreEqual("Call extension 204",new CallTarget(CallKind.Extension,"204").MenuText);
			Assert.AreEqual("",new CallTarget(CallKind.Home,"none").MenuText);
			Assert.AreEqual("Call (555)555-0123 (Ctrl+Enter)",ClickToCallTexts.GetToolTip(ClickToCallState.Ready,new CallTarget(CallKind.Home,"(555)555-0123"),true));
			Assert.AreEqual(ClickToCallTexts.NotRegistered,ClickToCallTexts.GetToolTip(ClickToCallState.NotRegistered,new CallTarget(CallKind.Home,"(555)555-0123"),true));
			Assert.AreEqual(CallNumber.TextNoNumber,ClickToCallTexts.GetToolTip(ClickToCallState.Ready,new CallTarget(CallKind.Home,""),true));
			Assert.AreEqual("",ClickToCallTexts.GetToolTip(ClickToCallState.Absent,new CallTarget(CallKind.Home,"(555)555-0123"),true));
		}

		[TestMethod]
		public void ForPatient_OneOrder_PreferredFirst_NoEmptyOrRepeated() {
			string hm="(555)555-0123";
			string wk="(555)555-0147";
			string wireless="(555)555-0188";
			string ice="(555)555-0199";
			CollectionAssert.AreEqual(new[] { CallKind.Wireless,CallKind.Home,CallKind.Work,CallKind.EmergencyContact },Kinds(hm,wk,wireless,ice,ContactMethod.None));
			CollectionAssert.AreEqual(new[] { CallKind.Home,CallKind.Wireless,CallKind.Work,CallKind.EmergencyContact },Kinds(hm,wk,wireless,ice,ContactMethod.HmPhone));
			CollectionAssert.AreEqual(new[] { CallKind.Work,CallKind.Wireless,CallKind.Home,CallKind.EmergencyContact },Kinds(hm,wk,wireless,ice,ContactMethod.WkPhone));
			CollectionAssert.AreEqual(new[] { CallKind.Wireless,CallKind.Home,CallKind.Work,CallKind.EmergencyContact },Kinds(hm,wk,wireless,ice,ContactMethod.TextMessage));
			CollectionAssert.AreEqual(new[] { CallKind.Wireless,CallKind.Home,CallKind.Work,CallKind.EmergencyContact },Kinds(hm,wk,wireless,ice,ContactMethod.Email));
			CollectionAssert.AreEqual(new[] { CallKind.Home },Kinds(hm,"","no number","",ContactMethod.WirelessPh),"empty and unparsed left out");
			CollectionAssert.AreEqual(new[] { CallKind.Home,CallKind.EmergencyContact },Kinds(hm,"555-555-0123",null,ice,ContactMethod.HmPhone),"the same digits once");
			List<CallTarget> listTargets=CallTargets.ForPatient(hm,wk,wireless,ice,ContactMethod.None,42);
			Assert.IsTrue(listTargets.All(x => x.PatNum==42));
		}

		private static CallKind[] Kinds(string? hm,string? wk,string? wireless,string? ice,ContactMethod contactMethod) {
			return CallTargets.ForPatient(hm,wk,wireless,ice,contactMethod,1).Select(x => x.Kind).ToArray();
		}
	}
}
