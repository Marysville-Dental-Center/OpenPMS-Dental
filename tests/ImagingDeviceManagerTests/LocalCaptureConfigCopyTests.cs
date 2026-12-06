// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Text;
using ImagingDeviceManager.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingDeviceManager.Tests {
	///<summary>DEVSET (docs/specs/sensor-settings-per-device.md): LocalCaptureConfig.CreatePathlessCopy, the in-memory copy the effective settings
	///are made from, which a stray Save cannot write; and Remove, which takes a device's shared keys out of capture.ini.</summary>
	[TestClass]
	public class LocalCaptureConfigCopyTests {
		private string _tempDir;

		[TestInitialize]
		public void Setup() {
			_tempDir=Path.Combine(Path.GetTempPath(),"LocalCaptureConfigCopyTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_tempDir);
		}

		[TestCleanup]
		public void Cleanup() {
			try {
				Directory.Delete(_tempDir,true);
			}
			catch {
			}
		}

		private string Write(string text) {
			string path=Path.Combine(_tempDir,"capture.ini");
			File.WriteAllBytes(path,new UTF8Encoding(false).GetBytes(text));
			return path;
		}

		[TestMethod]
		public void PathlessCopy_HasTheValues_ChangesStayInMemory_AndSaveWritesNothing() {
			string text="; this computer\r\n[Device.12]\r\nBits=8 ; old\r\nSource.Sensor.XRaySource=Handheld\r\n";
			string path=Write(text);
			LocalCaptureConfig config=LocalCaptureConfig.Load(path);
			config.Set("Device.12","Polarity","Invert");//pending in the original: the copy has it too
			LocalCaptureConfig copy=config.CreatePathlessCopy();
			Assert.IsNull(copy.PathPrimary);
			Assert.IsNull(copy.PathFallback);
			Assert.AreEqual(path,copy.PathLoaded,"Shown as the file it came from.");
			Assert.AreEqual("8",copy.GetString("Device.12","Bits"));
			Assert.AreEqual("Invert",copy.GetString("Device.12","Polarity"));
			Assert.IsTrue(copy.Set("Device.12","Bits","16"));
			Assert.IsTrue(copy.Remove("Device.12","Source.Sensor.XRaySource"));
			Assert.AreEqual("16",copy.GetString("Device.12","Bits"));
			Assert.IsFalse(copy.ContainsKey("Device.12","Source.Sensor.XRaySource"));
			Assert.AreEqual("8",config.GetString("Device.12","Bits"),"The original is unchanged.");
			Assert.IsFalse(copy.Save(),"No file to save to.");
			StringAssert.Contains(copy.LastError,"No capture.ini path is set");
			Assert.AreEqual(text,File.ReadAllText(path),"The file is untouched.");
		}

		[TestMethod]
		public void Remove_TakesEveryLineOfTheKeyOutOfItsSection_KeepsTheRest_AndSaves() {
			string path=Write("[Device.12]\r\nBits=8\r\nSource.Sensor.XRaySource=Wall ; shared now\r\nHeadless=1\r\n[Device.13]\r\nBits=14\r\n"
				+"[Device.12]\r\nbits=16\r\n");
			LocalCaptureConfig config=LocalCaptureConfig.Load(path);
			Assert.IsTrue(config.Remove("Device.12","BITS"));
			Assert.IsTrue(config.Remove("Device.12","Source.Sensor.XRaySource"));
			Assert.IsTrue(config.Remove("Device.12","NotThere"),"A key that is not there is no change.");
			Assert.IsTrue(config.HasUnsavedChanges);
			Assert.IsFalse(config.ContainsKey("Device.12","Bits"),"Both blocks of the section.");
			Assert.AreEqual("14",config.GetString("Device.13","Bits"),"Another device's section stays.");
			Assert.IsTrue(config.Save(),config.LastError);
			Assert.AreEqual("[Device.12]\r\nHeadless=1\r\n[Device.13]\r\nBits=14\r\n[Device.12]\r\n",File.ReadAllText(path));
			Assert.IsFalse(config.Remove("Device.12","Bad=Key"));
			Assert.IsFalse(config.Remove("Bad]Section","Bits"));
		}

		[TestMethod]
		public void Remove_AppliesToTheFileAsItIsWhenSaved() {
			string path=Write("[Device.12]\r\nBits=8\r\n");
			LocalCaptureConfig config=LocalCaptureConfig.Load(path);
			Assert.IsTrue(config.Remove("Device.12","Polarity"));
			//Someone added the key since the file was read: the save removes it from the file as it is then, and keeps the other edit.
			File.WriteAllText(path,"[Device.12]\r\nBits=8\r\nPolarity=Invert\r\nHeadless=1\r\n");
			Assert.IsTrue(config.Save(),config.LastError);
			Assert.AreEqual("[Device.12]\r\nBits=8\r\nHeadless=1\r\n",File.ReadAllText(path));
		}
	}
}
