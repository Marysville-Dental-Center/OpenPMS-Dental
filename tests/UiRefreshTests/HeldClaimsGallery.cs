// The gallery of HELD-CLAIMS (docs/specs/held-claims.md, section 5): Insurance Claims' toolbar with Held Claims, Clearinghouses with Payers, and
// the two new windows, as FitGallery draws them. FitGallery runs no Load and has no database, so the state is filled here, only when
// OPMS_UI_HELD_GALLERY_STATE is set: "before" draws the toolbar and Clearinghouses as they were (no API address) and the new windows empty;
// "after" with an API address and fictional rows (Example names, EX claim numbers). Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the held-claims windows (FitGallery, after its sample content).</summary>
	public static class HeldClaimsGallery {
		public const string VARIABLE_STATE="OPMS_UI_HELD_GALLERY_STATE";
		public const string WINDOW_CLAIMS_SEND="OpenPmsDental.FormClaimsSend";
		public const string WINDOW_CLEARINGHOUSES="OpenPmsDental.FormClearinghouses";
		public const string WINDOW_HELD="OpenPmsDental.FormClaimsHeld";
		public const string WINDOW_PAYERS="OpenPmsDental.FormClearinghousePayers";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(state!="before" && state!="after") {
				return;
			}
			bool isAfter=state=="after";
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			switch(window) {
				case WINDOW_CLAIMS_SEND:
					Set(form,"_isHeldClaimsShown",isAfter);
					Call(form,"LayoutToolBars");
					break;
				case WINDOW_CLEARINGHOUSES:
					if(isAfter) {
						Call(form,"MakeButPayers");
						//Made after FitGallery's 150% font pass: it takes Add's font, as LayoutManager gives it on screen.
						form.Controls.Find("butPayers",true)[0].Font=((Control)Get(form,"butAdd")).Font;
					}
					break;
				case WINDOW_HELD:
					//The constructor's texts, which FitGallery's sample content replaces: Show's two states and the line over the grid.
					OpenPmsDental.UI.ComboBox comboShow=(OpenPmsDental.UI.ComboBox)Get(form,"comboShow");
					comboShow.Items.Clear();
					comboShow.Items.Add("Held");
					comboShow.Items.Add("Failed");
					comboShow.SelectedIndex=0;
					//The box's text at the body font at the scale, as LayoutManager scales it on a 150% screen (as ChApiGallery).
					string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
					if(textScale.Trim()!="") {
						float scale=float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
						comboShow.Font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
					}
					Call(form,"FillInfo");
					Call(form,"FillGrid",isAfter ? MakeHeldRows() : new List<HeldClaimRow>());
					if(isAfter) {
						//HELD-FAX: the first claim's payer takes faxes; selected, as staff would, so Send by Fax shows enabled.
						OpenPmsDental.UI.GridOD gridMain=(OpenPmsDental.UI.GridOD)Get(form,"gridMain");
						gridMain.SetSelected(0,true);
						Call(form,"SetFaxButton");
					}
					break;
				case WINDOW_PAYERS:
					((Control)Get(form,"labelSetting")).Text=OpenPmsApiHeldClaims.MessageSettingLine;
					Call(form,"FillGrid",isAfter ? MakePayerRows() : new List<ClearinghousePayerRow>());
					break;
			}
		}

		private static List<HeldClaimRow> MakeHeldRows() {
			DateTime dateTime=new DateTime(2026,12,6,9,15,0);
			return new List<HeldClaimRow> {
				new HeldClaimRow { DeliveryNum=3,DateCreated=dateTime,PatientName="Example, Avery",CarrierName="Example Dental Plan",ClaimIdentifier="EX1003",
					How="Electronic",State="Held",IsHeld=true,HasFax=true,IsFaxOk=true },
				new HeldClaimRow { DeliveryNum=2,DateCreated=dateTime.AddMinutes(-40),PatientName="Sample, Jordan",CarrierName="Example Dental Plan",
					ClaimIdentifier="EX1002",How="Electronic, Mail",State="Held",IsHeld=true },
				new HeldClaimRow { DeliveryNum=1,DateCreated=dateTime.AddDays(-1),PatientName="Test, Riley",CarrierName="Example Mutual",
					ClaimIdentifier="EX1001",How="Electronic",State="Held",IsHeld=true },
			};
		}

		private static List<ClearinghousePayerRow> MakePayerRows() {
			return new List<ClearinghousePayerRow> {
				new ClearinghousePayerRow { PayerNum=1,Name="Example Dental Plan",PayerIds="EX001, EX002",Carriers="Example Dental Plan",
					Channels="Electronic (Ok), Mail (Ok)",IsSettingUsed=true,IsAutomatic=false },
				new ClearinghousePayerRow { PayerNum=2,Name="Example Mutual",PayerIds="EX100",Carriers="Example Mutual",
					Channels="Electronic (Ok), Mail (Ok)",IsSettingUsed=true,IsAutomatic=true },
				new ClearinghousePayerRow { PayerNum=3,Name="Sample Benefits",PayerIds="EX200",Carriers="Sample Benefits",Channels="Mail (Ok)" },
			};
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
