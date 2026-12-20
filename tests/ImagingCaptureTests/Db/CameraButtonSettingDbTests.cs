// IMG-CAMBUTTON (docs/specs/imaging-camera-button.md): the Camera button setting on the scratch database: a missing row is Quick photos, a save
// writes the forksetting row and one Setup entry naming both choices, an unchanged save writes nothing, and a user without Setup is refused.
// The row is removed when each test ends. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using ImagingCapture.Photo;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests.Db {
	[TestClass]
	public class CameraButtonSettingDbTests {
		private const string LOG_START="Camera button opens changed from ";

		[TestInitialize]
		public void Init() {
			CaptureDb.Begin();
			DeleteRow();
		}

		[TestCleanup]
		public void Cleanup() {
			DeleteRow();
		}

		private static void DeleteRow() {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+POut.String(CameraButtonSetting.KEY_NAME)+"'");
			ForkSettings.GetTableFromCache(true);
		}

		private static string GetStoredValue() {
			return DataCore.GetScalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+POut.String(CameraButtonSetting.KEY_NAME)+"'");
		}

		private static List<SecurityLog> GetEntries() {
			return OpenPmsDentalBusiness.Crud.SecurityLogCrud.SelectMany("SELECT * FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.Setup)
				+" AND LogText LIKE '"+POut.String(LOG_START)+"%' ORDER BY SecurityLogNum");
		}

		[TestMethod]
		public void MissingRow_ReadsQuickPhotos() {
			Assert.AreEqual("",GetStoredValue());
			Assert.AreEqual(CameraButtonChoice.Default,CameraButtonSetting.Get());
		}

		[TestMethod]
		public void Save_WritesTheRow_AndOneSetupEntryNamingBothChoices() {
			int countBefore=GetEntries().Count;
			CameraButtonChoice choiceMount=new CameraButtonChoice(CameraButtonOpens.PhotoMount,12);
			Assert.IsTrue(CameraButtonSetting.Save(CameraButtonChoice.Default,choiceMount,x => x==12 ? "Intraoral 5 synthetic" : null));
			Assert.AreEqual("MountDef:12",GetStoredValue());
			Assert.AreEqual(choiceMount,CameraButtonSetting.Get(),"The saving computer's cache has it at once.");
			List<SecurityLog> listEntries=GetEntries();
			Assert.AreEqual(countBefore+1,listEntries.Count,CaptureDb.Texts(listEntries));
			StringAssert.StartsWith(listEntries.Last().LogText,
				"Camera button opens changed from Quick photos to the photo mount layout \"Intraoral 5 synthetic\" (MountDefNum 12): ");
			StringAssert.Contains(listEntries.Last().LogText,CameraButtonSetting.KEY_NAME+" (none) to MountDef:12");
			Assert.AreEqual(0,listEntries.Last().PatNum);
			//Unchanged: nothing written, nothing logged.
			Assert.IsFalse(CameraButtonSetting.Save(choiceMount,new CameraButtonChoice(CameraButtonOpens.PhotoMount,12),null));
			Assert.AreEqual(countBefore+1,GetEntries().Count);
			//Back to the last session used: one more entry.
			Assert.IsTrue(CameraButtonSetting.Save(choiceMount,new CameraButtonChoice(CameraButtonOpens.LastSession),null));
			Assert.AreEqual("LastSession",GetStoredValue());
			StringAssert.StartsWith(GetEntries().Last().LogText,
				"Camera button opens changed from the photo mount layout MountDefNum 12 to The last session used: ");
		}

		[TestMethod]
		public void Save_WithoutSetup_IsRefused_AndChangesNothing() {
			int countBefore=GetEntries().Count;
			CaptureDb.LogInWith(EnumPermType.ImageCreate);
			Assert.ThrowsExactly<ApplicationException>(() => CameraButtonSetting.Save(CameraButtonChoice.Default,
				new CameraButtonChoice(CameraButtonOpens.LastSession),null));
			Assert.AreEqual("",GetStoredValue());
			Assert.AreEqual(countBefore,GetEntries().Count);
			Assert.AreEqual(CameraButtonChoice.Default,CameraButtonSetting.Get());
		}
	}
}
