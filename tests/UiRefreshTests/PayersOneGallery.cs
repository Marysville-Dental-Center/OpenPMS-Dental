// The gallery of PAYERS-ONE (docs/specs/consistency-fixes.md, section 5; docs/port-notes/PAYERS-ONE.md), as FitGallery draws the windows after
// HeldClaimsGallery's state: OPMS_UI_PAYERSONE_GALLERY_STATE "list" draws Clearinghouse Payers with "Other clearinghouses' payer IDs..." (another
// clearinghouse a default); "picker" as Insurance Plan's Search IDs opens it (OK and Cancel, the first payer selected); "picker-failed" the
// picker when the API's payers could not be read (no rows, "Use the Payer IDs list"); "api" draws Payer IDs (FormElectIDs) with its line
// and Clearinghouse Payers button, "other" without them (another clearinghouse is the dental default: the grid in their place, as Open
// Dental has it). Fictional payers only; nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of PAYERS-ONE's windows (FitGallery, after HeldClaimsGallery).</summary>
	public static class PayersOneGallery {
		public const string VARIABLE_STATE="OPMS_UI_PAYERSONE_GALLERY_STATE";
		public const string WINDOW_PAYERS="OpenPmsDental.FormClearinghousePayers";
		public const string WINDOW_PAYER_IDS="OpenPmsDental.FormElectIDs";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(state=="") {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			if(window==WINDOW_PAYERS && (state=="list" || state=="picker" || state=="picker-failed")) {
				Set(form,"_funcElectIds",new Func<List<OpenPmsDentalBusiness.ElectID>>(HeldClaimsGallery.MakeElectIds));
				((Control)Get(form,"labelSetting")).Text=OpenPmsApiClaimsToSend.MessageSettingLine;
				Set(form,"_isOtherClearinghouseUsed",state=="list");
				Set(form,"_isReadFailed",state=="picker-failed");
				form.GetType().GetProperty("IsSelectMode",FLAGS)!.SetValue(form,state!="list");
				Call(form,"SetMode");
				Call(form,"FillGrid",state=="picker-failed" ? new List<ClearinghousePayerRow>() : HeldClaimsGallery.MakePayerRows());
				if(state=="picker") {
					((OpenPmsDental.UI.GridOD)Get(form,"gridMain")).SetSelected(0,true);
				}
				return;
			}
			if(window==WINDOW_PAYER_IDS && (state=="api" || state=="other")) {
				Call(form,"SetOtherClearinghousesLine",state=="api");
			}
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Set(Form form,string name,object value) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			fieldInfo.SetValue(form,value);
		}

		private static void Call(Form form,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=form.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(form.GetType().Name,name);
			methodInfo.Invoke(form,arrayArgs);
		}
	}
}
