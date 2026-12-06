// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Linq;
using ImagingCapture.Settings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingCaptureTests {
	///<summary>FB-1 and IMG-CAPLABEL: the names Capture settings shows for capability numbers, condition codes and image information items,
	///and the hex numbers it stores for them.</summary>
	[TestClass]
	public class CaptureCapabilityNamesTests {
		private static CaptureCapabilityNames Names() {
			CaptureCapabilityNames names=new CaptureCapabilityNames();
			names.Add(CaptureSettingKind.Capability,0x8001,"Continuous mode (1.6)","Keeps the sensor ready.",true);
			names.Add(CaptureSettingKind.Capability,0x8002,"Safe disable","",true);
			names.Add(0x8002,"MY_SAFE");//capture.ini, after the driver: the driver's name stays
			names.Add(0x8005,"MY_SETTINGS");
			names.Add(CaptureSettingKind.CodeList,0x8006,"Images pending","",true);
			names.Add(CaptureSettingKind.CodeList,0x8007,"Closing","",true);
			names.Add(CaptureSettingKind.DisplayItem,0x8001,"Display image","",true);
			return names;
		}

		[TestMethod]
		public void Display_NamesForNumbers_UnnamedMarked_OtherTextAsWritten() {
			CaptureCapabilityNames names=Names();
			Assert.AreEqual("Continuous mode (1.6)",names.ToDisplay(CaptureSettingKind.Capability,"0x8001"));
			Assert.AreEqual("Safe disable",names.ToDisplay(CaptureSettingKind.Capability,"8002"),"Without 0x, as capture.ini reads it.");
			Assert.AreEqual("MY_SETTINGS",names.ToDisplay("0x8005"));
			Assert.AreEqual("0x8009 (unnamed)",names.ToDisplay(CaptureSettingKind.Capability,"0x8009"));
			Assert.AreEqual("0x8009",names.ToEditText(CaptureSettingKind.Capability,"0x8009"),"The value box keeps what can be stored.");
			Assert.AreEqual("",names.ToDisplay(CaptureSettingKind.Capability,""));
			Assert.AreEqual("Images pending | Closing | 0x8008 (unnamed)",names.ToDisplay(CaptureSettingKind.CodeList,"0x8006|0x8007|0x8008"));
			Assert.AreEqual("Display image",names.ToDisplay(CaptureSettingKind.DisplayItem,"0x8001"));
			Assert.AreEqual("0x8001",new CaptureCapabilityNames().ToDisplay(CaptureSettingKind.Capability,"0x8001"),"No names: as written, not marked.");
			Assert.AreEqual("8",names.ToDisplay(CaptureSettingKind.WholeNumber,"8"));
		}

		[TestMethod]
		public void Stored_NamesBecomeHex_AnyCase_ThePerKindNamesOnly() {
			CaptureCapabilityNames names=Names();
			Assert.AreEqual("0x8001",names.ToStored(CaptureSettingKind.Capability,"continuous mode (1.6)"),"A label with parentheses.");
			Assert.AreEqual("Continuous mode",names.ToStored(CaptureSettingKind.Capability,"Continuous mode"),"Part of a name is not the name.");
			Assert.AreEqual("0x8002",names.ToStored("SAFE DISABLE"));
			Assert.AreEqual("0x8005",names.ToStored("my_settings"));
			Assert.AreEqual("MY_SAFE",names.ToStored("MY_SAFE"),"capture.ini's name for a number the driver named is not added.");
			Assert.AreEqual("0x8009",names.ToStored(CaptureSettingKind.Capability,"0x8009 (unnamed)"));
			Assert.AreEqual("0x8006|0x8007|0x8008",names.ToStored(CaptureSettingKind.CodeList,"Images pending | closing | 0x8008"));
			Assert.AreEqual("Images pending",names.ToStored(CaptureSettingKind.Capability,"Images pending"),"A code's name is no capability's.");
			Assert.AreEqual("0x8001",names.ToStored(CaptureSettingKind.DisplayItem,"Display image"));
			Assert.AreEqual("",names.ToStored(CaptureSettingKind.CodeList,""));
		}

		[TestMethod]
		public void Choices_AndHelp() {
			CaptureCapabilityNames names=Names();
			CollectionAssert.AreEqual(new[] { "0x8001","0x8002","0x8005" },names.GetChoices(CaptureSettingKind.Capability).Select(x => x.Key).ToArray());
			CollectionAssert.AreEqual(new[] { "Continuous mode (1.6)","Safe disable","MY_SETTINGS" },
				names.GetChoices(CaptureSettingKind.Capability).Select(x => x.Value).ToArray());
			Assert.AreEqual("Continuous mode (1.6): Keeps the sensor ready. (0x8001, named by the sensor driver).",
				names.GetHelp(CaptureSettingKind.Capability,"0x8001"));
			Assert.AreEqual("MY_SETTINGS (0x8005).",names.GetHelp(CaptureSettingKind.Capability,"0x8005"));
			StringAssert.StartsWith(names.GetHelp(CaptureSettingKind.Capability,""),"Pick one, or type its name or number:");
			StringAssert.StartsWith(names.GetHelp(CaptureSettingKind.CodeList,"0x8006"),"Type the names or numbers, separated by |:");
			StringAssert.StartsWith(new CaptureCapabilityNames().GetHelp(),"Run Test capture once");
			Assert.AreEqual("",names.GetHelp(CaptureSettingKind.Switch,"1"));
			Assert.AreEqual(3,names.Count);
		}
	}
}
