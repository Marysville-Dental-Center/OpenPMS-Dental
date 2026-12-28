// The settings of the schedule copy (docs/specs/schedule-copy.md, section 6) on Preferences' page Appointments > General: saved for the practice, but "Not on this computer" on this computer; and there only in a version
// that reads the schedule through the API. On this run's scratch database, with a folder of the test's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace ODOPTSTests {
	[TestClass]
	public class ScheduleCopySettingsTests {
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_folder=Path.Combine(Path.GetTempPath(),"opms-schedule-"+Guid.NewGuid().ToString("N"));
			ScheduleCopyFiles.FolderOverride=_folder;
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
		}

		[TestCleanup]
		public void TestCleanup() {
			ScheduleCopyFiles.FolderOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,recursive:true);
			}
			if(ScratchDb.SkipReason==null) {
				DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey LIKE 'ScheduleCopy%'");
				ForkSettings.GetTableFromCache(true);
			}
		}

		private static List<string> Save(Action<UserControlApptGeneral> action,bool isSaved=true) {
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				dialogResult=formPreferences.ShowDialog();
			},new[] { DialogResult.OK,DialogResult.Yes },form => {
				if(form is FormPreferences formPreferences) {
					action(AccessRig.Get<UserControlApptGeneral>(formPreferences,"userControlApptGeneral"));
					AccessRig.Call(formPreferences,"butSave_Click");
				}
			});
			Assert.AreEqual(isSaved,dialogResult==DialogResult.OK,string.Join("\r\n",listMessages));
			return listMessages;
		}

		private static List<string> GetRows() {
			return DataCore.GetTable("SELECT SettingKey,SettingValue FROM forksetting WHERE SettingKey LIKE 'ScheduleCopy%' ORDER BY SettingKey").Select().Select(x => x[0]+"="+x[1]).ToList();
		}

		private static OpenPmsDental.UI.CheckBox GetCheck(UserControlApptGeneral userControlApptGeneral,string field) {
			return AccessRig.Get<OpenPmsDental.UI.CheckBox>(userControlApptGeneral,field);
		}

		private static bool IsThere(UserControlApptGeneral userControlApptGeneral) {
			Control control=AccessRig.Get<Control>(userControlApptGeneral,"groupBoxScheduleCopy");
			//Visible is false while another page is on top: the control's own state is asked
			return (bool)typeof(Control).GetMethod("GetState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(control,new[] { Enum.ToObject(
				typeof(Control).GetMethod("GetState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetParameters()[0].ParameterType,2) })!;
		}

		[TestMethod]
		public void ThePage_SavesForThePractice_AndForThisComputer() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
			Save(x => {
				Assert.IsTrue(IsThere(x));
				Assert.IsTrue(GetCheck(x,"checkScheduleCopy").Checked);
				Assert.AreEqual("15",AccessRig.Get<Control>(x,"textScheduleCopyMinutes").Text);
				Assert.AreEqual("1",AccessRig.Get<Control>(x,"textScheduleCopyDays").Text);
			});
			CollectionAssert.AreEqual(new string[0],GetRows(),"Nothing changed, nothing written.");
			Save(x => {
				AccessRig.Get<Control>(x,"textScheduleCopyMinutes").Text="30";
				AccessRig.Get<Control>(x,"textScheduleCopyDays").Text="2";
				GetCheck(x,"checkScheduleCopyOff").Checked=true;
			});
			CollectionAssert.AreEqual(new[] { "ScheduleCopyDaysAhead=2","ScheduleCopyMinutes=30" },GetRows());
			Assert.IsTrue(ScheduleCopyComputerSetting.IsOff());
			ScheduleCopySettings scheduleCopySettings=ScheduleCopySettings.FromCache();
			Assert.AreEqual("True 30 2",scheduleCopySettings.IsOn+" "+scheduleCopySettings.Minutes+" "+scheduleCopySettings.DaysAhead);
			Save(x => {
				GetCheck(x,"checkScheduleCopy").Checked=false;
				GetCheck(x,"checkScheduleCopyOff").Checked=false;
			});
			Assert.IsFalse(ScheduleCopySettings.FromCache().IsOn);
			Assert.IsFalse(ScheduleCopyComputerSetting.IsOff());
			Save(x => AccessRig.Get<Control>(x,"textScheduleCopyMinutes").Text="2",isSaved:false);
			Assert.AreEqual(30,ScheduleCopySettings.FromCache().Minutes);
		}

		[TestMethod]
		public void WithoutTheReadingThroughTheApi_ThePageSaysNothingOfIt() {
			Save(x => {
				Assert.IsFalse(IsThere(x));
				GetCheck(x,"checkScheduleCopy").Checked=false;
			});
			CollectionAssert.AreEqual(new string[0],GetRows());
			Assert.IsFalse(Directory.Exists(_folder));
		}

		[TestMethod]
		public void ASettingOfThisComputerThatCannotBeRead_IsOff() {
			Assert.IsFalse(ScheduleCopyComputerSetting.IsOff());
			ScheduleCopyComputerSetting.Save(false);
			Assert.IsFalse(ScheduleCopyComputerSetting.IsOff());
			File.WriteAllText(Directory.GetFiles(_folder).Single(),"half");
			Assert.IsTrue(ScheduleCopyComputerSetting.IsOff());
		}
	}
}
