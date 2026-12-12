// The gallery of CH-PAYERCARRIER (docs/specs/consistency-fixes.md, section 2; docs/port-notes/CH-PAYERCARRIER.md), as FitGallery draws Edit
// Carrier: OPMS_UI_PAYERCARRIER_GALLERY_STATE "api" fills a fictional carrier (its Tax ID too) and shows the line under Send Electronically with
// Payer... (a payer serves it); "api-none" the line when no payer serves it yet (no Payer...); "other" without the API as the dental clearinghouse
// (the line hidden, the rows under it moved up, as Load does). Edit Payer's states are HeldClaimsGallery's. Fictional values only; nothing is
// shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Edit Carrier's Tax ID and payer line (FitGallery).</summary>
	public static class PayerCarrierGallery {
		public const string VARIABLE_STATE="OPMS_UI_PAYERCARRIER_GALLERY_STATE";
		public const string WINDOW_CARRIER_EDIT="OpenPmsDental.FormCarrierEdit";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(window!=WINDOW_CARRIER_EDIT || (state!="api" && state!="api-none" && state!="other")) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			((Control)Get(form,"textCarrierNum")).Text="51";
			((Control)Get(form,"textCarrierName")).Text="Example Dental Plan";
			((Control)Get(form,"textPhone")).Text="(555) 010-0151";
			((Control)Get(form,"textAddress")).Text="PO Box 0100";
			((Control)Get(form,"textCity")).Text="Springfield";
			((Control)Get(form,"textState")).Text="ST";
			((Control)Get(form,"textZip")).Text="00010";
			((Control)Get(form,"textElectID")).Text="EX001";
			((Control)Get(form,"textTaxId")).Text="00-0000005";
			if(state=="other") {
				//As Load's PayerLine_Hide: the line and Payer... hidden, the rows under them and the window's bottom moved up. The gallery lays the
				//window out at its scale itself, so the moves are plain (LayoutManager's moves and the bottom bar's anchors would lay it out again).
				Control labelPayerLine=(Control)Get(form,"labelPayerLine");
				Control comboCob=(Control)Get(form,"comboCobSendPaidByInsAt");
				labelPayerLine.Visible=false;
				((Control)Get(form,"butPayer")).Visible=false;
				int shift=comboCob.Top-labelPayerLine.Top;
				foreach(Control control in labelPayerLine.Parent!.Controls) {
					if(control.Top>=comboCob.Top) {
						control.Top-=shift;
					}
				}
				root.Height-=shift;
				return;
			}
			CarrierPayer carrierPayer=state=="api" ? new CarrierPayer { IsRead=true,PayerNum=1,PayerName="Example Dental Plan" } : new CarrierPayer { IsRead=true };
			Call(form,"PayerLine_Show",carrierPayer);
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Call(Form form,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=form.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(form.GetType().Name,name);
			methodInfo.Invoke(form,arrayArgs);
		}
	}
}
