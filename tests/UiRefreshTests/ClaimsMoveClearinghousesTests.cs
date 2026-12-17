// CLAIMS-MOVE (docs/specs/claims-move-program.md, sections 2 and 5): Clearinghouses' Claims group under the list (Legacy Open Dental claims and
// the time the OpenPMS API makes each day's claims), inside the window's own size, the list shorter for it; with the OpenPMS API owning the
// claims area, Add and the report computer's settings hidden. The window is built, never shown; no database (the setting reads as on).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ClaimsMoveClearinghousesTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static Control Get(Form form,string name) {
			return (Control)(form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name));
		}

		///<summary>The window built as the gallery builds it (its LayoutManager as at Load), then the Claims group made; actionCheck reads it.</summary>
		private static void Check(bool isServed,Action<Form> actionCheck) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using BuiltWindow builtWindow=Build();
				ClaimsMoveGallery.Show(builtWindow.Form,isServed);
				actionCheck(builtWindow.Form);
			});
		}

		private static BuiltWindow Build() {
			return WindowBuilder.Build(WindowBuilder.GetScanTypes().First(x => x.WindowKey==ClaimsMoveGallery.WINDOW));
		}

		[TestMethod]
		public void ClaimsGroup_UnderTheList_InsideTheWindow_NothingOverlaps() {
			Size sizeDesigned=Size.Empty;
			int bottomGridDesigned=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using BuiltWindow builtWindow=Build();
				sizeDesigned=builtWindow.Form.ClientSize;
				bottomGridDesigned=Get(builtWindow.Form,"gridMain").Bottom;
			});
			Check(false,form => {
				Control gridMain=Get(form,"gridMain");
				Control groupClaims=Get(form,"_groupClaims");
				Assert.AreEqual(sizeDesigned,form.ClientSize,"The window keeps its size.");
				Assert.IsTrue(groupClaims.Top>gridMain.Bottom,"Under the list.");
				Assert.IsTrue(groupClaims.Bottom<=bottomGridDesigned,"In the list's old place, above the report settings: group "+groupClaims.Bounds+", grid "
					+gridMain.Bounds+", designed bottom "+bottomGridDesigned);
				Assert.IsTrue(groupClaims.Bottom<Get(form,"groupRecieveSettings").Top);
				Assert.AreEqual(gridMain.Left,groupClaims.Left);
				Assert.AreEqual(gridMain.Width,groupClaims.Width);
				Control[] arrayChildren=groupClaims.Controls.Cast<Control>().OrderBy(x => x.Left).ToArray();
				Assert.AreEqual(4,arrayChildren.Length);
				for(int i=0;i<arrayChildren.Length;i++) {
					Assert.IsTrue(arrayChildren[i].Right<=groupClaims.ClientSize.Width,arrayChildren[i].Name+" inside the group.");
					Assert.IsTrue(arrayChildren[i].Bottom<=groupClaims.ClientSize.Height,arrayChildren[i].Name+" inside the group.");
					if(i>0) {
						Assert.IsTrue(arrayChildren[i].Left>=arrayChildren[i-1].Right,arrayChildren[i].Name+" after "+arrayChildren[i-1].Name);
					}
				}
				OpenPmsDental.UI.CheckBox checkLegacy=(OpenPmsDental.UI.CheckBox)Get(form,"_checkLegacyClaims");
				Assert.AreEqual(ClaimsLegacySetting.TextLegacyName,checkLegacy.Text);
				Assert.IsTrue(checkLegacy.Checked,"No row reads as on, as the API reads it.");
				Assert.IsFalse(string.IsNullOrWhiteSpace(Get(form,"_textClaimCreationTime").Text),"The time shows its default.");
			});
		}

		[TestMethod]
		public void ApiOwnsTheArea_AddAndTheReportSettingsHidden_TheGroupStays() {
			Check(false,form => {
				Assert.IsTrue(IsVisibleSet(Get(form,"butAdd")));
				Assert.IsTrue(IsVisibleSet(Get(form,"groupRecieveSettings")));
			});
			Check(true,form => {
				Assert.IsFalse(IsVisibleSet(Get(form,"butAdd")),"Only the OpenPMS API connection: nothing to add.");
				Assert.IsFalse(IsVisibleSet(Get(form,"groupRecieveSettings")),"The API imports every report.");
				Assert.IsTrue(IsVisibleSet(Get(form,"_groupClaims")));
			});
		}

		///<summary>The control's own visible flag (Control.Visible also needs the window shown).</summary>
		private static bool IsVisibleSet(Control control) {
			MethodInfo methodInfo=typeof(Control).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic)
				.Single(x => x.Name=="GetState" && x.GetParameters().Length==1
					&& (x.GetParameters()[0].ParameterType==typeof(int) || x.GetParameters()[0].ParameterType.IsEnum));
			Type typeParameter=methodInfo.GetParameters()[0].ParameterType;
			object flag=typeParameter.IsEnum ? Enum.ToObject(typeParameter,0x2) : 0x2;
			return (bool)methodInfo.Invoke(control,new[] { flag })!;
		}
	}
}
