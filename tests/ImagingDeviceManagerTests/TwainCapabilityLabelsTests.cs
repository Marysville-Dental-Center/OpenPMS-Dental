// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.TwainProtocol;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingDeviceManager.Tests {
	///<summary>IMG-CAPLABEL (docs/specs/capture-capability-labels.md): the session asks the source for the label and help of each custom
	///capability it lists, keeps what passes the checks, and saves it beside capture.ini; TwainCapabilityLabels' checks and file.</summary>
	[TestClass]
	public class TwainCapabilityLabelsTests {
		private CaptureSessionHarness _harness;

		[TestInitialize]
		public void Setup() {
			_harness=new CaptureSessionHarness();
			_harness.Helper.ListExposures.Add(SessionHarness.Exposure(8));
		}

		[TestCleanup]
		public void Cleanup() {
			_harness.Dispose();
		}

		private FakeHelperSource Helper => _harness.Helper;

		private static byte[] Utf8(string text) {
			return Encoding.UTF8.GetBytes(text);
		}

		private string FilePath => Path.Combine(_harness.Folder,TwainCapabilityLabels.GetFileName(12));

		#region The session
		[TestMethod]
		public void Open_SourceNamesItsCapabilities_LabelAndHelpKept_SavedBesideCaptureIni() {
			Helper.ListSupportedCaps=new List<ushort> { Tw.CAP_XFERCOUNT,0x8002,0x8001,0x8005 };
			Helper.DictLabels[0x8001]=Utf8("Continuous mode");
			Helper.DictHelps[0x8001]=Utf8("Keeps the sensor ready between slots; each image is offered as it is taken.");
			Helper.DictLabels[0x8002]=Utf8("  Safe   disable ");
			TwainCaptureOpenResult result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			List<TwainCapabilityLabel> listLabels=result.SourceInfo.ListCapabilityLabels;
			CollectionAssert.AreEqual(new[] { 0x8001,0x8002 },listLabels.Select(x => (int)x.Number).ToArray(),"Custom ones only, in order; 0x8005 has no label.");
			Assert.AreEqual("Continuous mode",listLabels[0].Label);
			Assert.AreEqual("Keeps the sensor ready between slots; each image is offered as it is taken.",listLabels[0].Help);
			Assert.AreEqual("Safe disable",listLabels[1].Label,"Spaces trimmed and made one.");
			Assert.AreEqual("",listLabels[1].Help);
			List<TwainCapabilityLabel> listSaved=TwainCapabilityLabels.Read(_harness.Folder,12);
			CollectionAssert.AreEqual(new[] { "Continuous mode","Safe disable" },listSaved.Select(x => x.Label).ToArray());
			Assert.IsTrue(_harness.HasLog("names its capabilities, for Capture settings: Continuous mode (0x8001), Safe disable (0x8002)"),_harness.LogText);
			Assert.AreEqual(4,Helper.State,"Only read: the source stays open in state 4.");
		}

		[DataTestMethod]
		[DataRow(Tw.TWTY_STR32)]
		[DataRow(Tw.TWTY_STR64)]
		[DataRow(Tw.TWTY_STR128)]
		[DataRow(Tw.TWTY_STR255)]
		[DataRow(Tw.TWTY_STR1024)]
		[DataRow(Tw.TWTY_HANDLE)]
		public void Open_EachStringForm_Read(ushort itemType) {
			Helper.LabelItemType=itemType;
			Helper.ListSupportedCaps=new List<ushort> { 0x8001 };
			Helper.DictLabels[0x8001]=Utf8("Continuous mode é");
			TwainCaptureOpenResult result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			Assert.AreEqual("Continuous mode é",result.SourceInfo.ListCapabilityLabels.Single().Label);
		}

		[TestMethod]
		public void Open_LabelsThatDoNotPass_Refused_WithTheReason_OthersKept() {
			Helper.ListSupportedCaps=new List<ushort> { 0x8001,0x8002,0x8003,0x8004,0x8005 };
			Helper.DictLabels[0x8001]=Utf8("Continuous\u0007mode");
			Helper.DictLabels[0x8002]=Utf8(new string('a',65));
			Helper.DictLabels[0x8003]=new byte[] { 0x41,0xff,0xfe };
			Helper.DictLabels[0x8004]=Utf8("<script>");
			Helper.DictLabels[0x8005]=Utf8("Driver settings");
			Helper.DictHelps[0x8005]=Utf8("Line one\r\nline two");
			Helper.LabelItemType=Tw.TWTY_STR255;
			TwainCaptureOpenResult result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			TwainCapabilityLabel label=result.SourceInfo.ListCapabilityLabels.Single();
			Assert.AreEqual(0x8005,label.Number);
			Assert.AreEqual("",label.Help,"A help with control characters is refused; the label stays.");
			Assert.IsTrue(_harness.HasLog("capability 0x8001 was refused: a control character"),_harness.LogText);
			Assert.IsTrue(_harness.HasLog("capability 0x8002 was refused: longer than 64 characters"),_harness.LogText);
			Assert.IsTrue(_harness.HasLog("capability 0x8003 was refused: not UTF-8"),_harness.LogText);
			Assert.IsTrue(_harness.HasLog("capability 0x8004 was refused: the character '<'"),_harness.LogText);
			Assert.IsTrue(_harness.HasLog("The help of capability 0x8005 (Driver settings) was refused: a control character"),_harness.LogText);
		}

		[TestMethod]
		public void Open_AnswerInAnotherForm_Refused() {
			Helper.ListSupportedCaps=new List<ushort> { 0x8001,0x8002 };
			Helper.DictLabels[0x8001]=Utf8("Continuous mode");
			Helper.LabelItemType=Tw.TWTY_UINT16;
			TwainCaptureOpenResult result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			Assert.AreEqual(0,result.SourceInfo.ListCapabilityLabels.Count);
			Assert.IsTrue(_harness.HasLog("capability 0x8001 was refused: item type 0x0004, not a string"),_harness.LogText);
			Assert.IsFalse(File.Exists(FilePath));
		}

		[TestMethod]
		public void Open_NotOneValue_Refused() {
			Helper.ListSupportedCaps=new List<ushort> { 0x8001 };
			Helper.DictLabels[0x8001]=Utf8("Continuous mode");
			Helper.LabelConType=Tw.TWON_ARRAY;
			TwainCaptureOpenResult result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			Assert.AreEqual(0,result.SourceInfo.ListCapabilityLabels.Count);
			Assert.IsTrue(_harness.HasLog("capability 0x8001 was refused: not a TW_ONEVALUE"),_harness.LogText);
		}

		[TestMethod]
		public void Open_SourceWithoutNames_NothingSaved_NothingLogged() {
			//A TWAIN 1 source: no CAP_SUPPORTEDCAPS answer.
			TwainCaptureOpenResult result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			Assert.AreEqual(0,result.SourceInfo.ListCapabilityLabels.Count);
			Assert.IsFalse(File.Exists(FilePath));
			Assert.IsFalse(_harness.HasLog("names its capabilities"),_harness.LogText);
			//Lists them but names none (a 1.5 source: TWCC_BADPROTOCOL to MSG_GETLABEL).
			_harness.Dispose();
			_harness=new CaptureSessionHarness();
			_harness.Helper.ListSupportedCaps=new List<ushort> { 0x8001,0x8002 };
			result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			Assert.AreEqual(0,result.SourceInfo.ListCapabilityLabels.Count);
			Assert.IsFalse(_harness.HasLog("was refused"),_harness.LogText);
			Assert.IsFalse(File.Exists(FilePath));
		}

		[TestMethod]
		public void Open_MoreThan64Custom_TheFirst64Read() {
			Helper.ListSupportedCaps=Enumerable.Range(0x8001,70).Select(x => (ushort)x).ToList();
			foreach(ushort number in Helper.ListSupportedCaps) {
				Helper.DictLabels[number]=Utf8("Capability "+number);
			}
			TwainCaptureOpenResult result=_harness.Open();
			Assert.IsTrue(result.IsOpen,result.ErrorText);
			Assert.AreEqual(64,result.SourceInfo.ListCapabilityLabels.Count);
			Assert.AreEqual(0x8040,result.SourceInfo.ListCapabilityLabels.Last().Number);
			Assert.IsTrue(_harness.HasLog("lists 70 custom capabilities; the names of the first 64 are read"),_harness.LogText);
		}
		#endregion The session

		#region The checks and the file
		[TestMethod]
		public void CleanLabel_AndHelp() {
			string refusal;
			Assert.AreEqual("Continuous mode (1.6)",TwainCapabilityLabels.CleanLabel(" Continuous  mode (1.6) ",out refusal));
			Assert.AreEqual("Contrôle d'exposition",TwainCapabilityLabels.CleanLabel("Contrôle d'exposition",out refusal),"Letters of any language.");
			Assert.IsNull(TwainCapabilityLabels.CleanLabel("",out refusal));
			Assert.AreEqual("empty",refusal);
			Assert.IsNull(TwainCapabilityLabels.CleanLabel("a;b",out refusal),"';' is help's, not a label's.");
			Assert.AreEqual("One; two! Three?",TwainCapabilityLabels.CleanHelp("One; two! Three?",out refusal));
			Assert.IsNull(TwainCapabilityLabels.CleanHelp("",out refusal));
			Assert.AreEqual("",refusal,"No help is no refusal.");
			string helpLong=string.Join(" ",Enumerable.Repeat("word",80));
			string helpCut=TwainCapabilityLabels.CleanHelp(helpLong,out refusal);
			Assert.IsTrue(helpCut.Length<=255 && helpCut.EndsWith("word...",StringComparison.Ordinal),helpCut);
		}

		///<summary>The texts the first contract 1.6 source sends (labels, help, condition code and image item names) pass unchanged: a rule made
		///stricter later must not drop them silently.</summary>
		[TestMethod]
		public void Contract16Texts_PassUnchanged() {
			string[] arrayLabels={ "Continuous mode","Safe disable","Redelivery","No activation","Driver settings","Driver settings description",
				"No calibration","No sensor","Sensor not accepted","Session timeout","Sensor software failed","Images pending","Closing",
				"Nothing to redeliver","Display image" };
			string[] arrayHelps={
				"Keeps the sensor ready between images; each image is offered to the program as soon as it is taken.",
				"Refuses to close the capture while images are still waiting, so no image is lost.",
				"Offers again the images of the last capture that the program did not receive.",
				"Shows the sensor window without taking the keyboard focus from the program.",
				"The driver's settings the program sends for this capture; empty ones keep the driver's own values.",
				"Describes the driver's settings: their names, allowed values, defaults and help." };
			string refusal;
			foreach(string label in arrayLabels) {
				Assert.AreEqual(label,TwainCapabilityLabels.CleanLabel(label,out refusal),label+": "+refusal);
			}
			foreach(string help in arrayHelps) {
				Assert.AreEqual(help,TwainCapabilityLabels.CleanHelp(help,out refusal),help+": "+refusal);
			}
		}

		[TestMethod]
		public void File_RoundTrip_WrittenOnlyWhenChanged_AndCheckedWhenRead() {
			string folder=_harness.Folder;
			List<TwainCapabilityLabel> listLabels=new List<TwainCapabilityLabel> {
				new TwainCapabilityLabel { Number=0x8002,Label="Safe disable",Help="" },
				new TwainCapabilityLabel { Number=0x8001,Label="Continuous mode",Help="Keeps the sensor ready." },
			};
			string json=TwainCapabilityLabels.ToJson("Sensor","1.6 build",listLabels);
			Assert.AreEqual("",TwainCapabilityLabels.Save(folder,12,json));
			DateTime dateTimeWritten=File.GetLastWriteTimeUtc(FilePath);
			Assert.AreEqual("",TwainCapabilityLabels.Save(folder,12,json));
			Assert.AreEqual(dateTimeWritten,File.GetLastWriteTimeUtc(FilePath),"Unchanged: not written again.");
			List<TwainCapabilityLabel> listRead=TwainCapabilityLabels.Read(folder,12);
			CollectionAssert.AreEqual(new[] { 0x8001,0x8002 },listRead.Select(x => (int)x.Number).ToArray());
			Assert.AreEqual("Keeps the sensor ready.",listRead[0].Help);
			//A hand-edited file is input too.
			string error;
			List<TwainCapabilityLabel> listParsed=TwainCapabilityLabels.Parse("{\"capabilities\":[{\"number\":4096,\"label\":\"Standard\"},"
				+"{\"number\":32769,\"label\":\"A\"},{\"number\":32769,\"label\":\"B\"},{\"number\":32770,\"label\":\"<b>\"},{\"number\":70000,\"label\":\"C\"}]}",
				out error);
			Assert.AreEqual("",error);
			Assert.AreEqual("A",listParsed.Single().Label,"Below 0x8000, a second 0x8001, a refused label and above 0xFFFF are left out.");
			Assert.AreEqual(0,TwainCapabilityLabels.Parse("not json",out error).Count);
			Assert.AreNotEqual("",error);
			Assert.AreEqual(0,TwainCapabilityLabels.Read(folder,13).Count,"No file: none.");
		}
		#endregion The checks and the file
	}
}
