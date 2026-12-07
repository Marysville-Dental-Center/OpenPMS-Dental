// The gallery of CH-API (docs/specs/clearinghouse-openpms-api.md, section 6): the clearinghouse setup window with OpenPMS API chosen, as
// FitGallery draws it. FitGallery runs no Load and has no database, so the state is filled here, only when OPMS_UI_CHAPI_GALLERY_STATE=1:
// the window's own methods hide what the API has no use for and show the connection line, with a fictional address (example.com).
// Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the clearinghouse setup window (FitGallery, after its sample content).</summary>
	public static class ChApiGallery {
		public const string VARIABLE_STATE="OPMS_UI_CHAPI_GALLERY_STATE";
		public const string WINDOW="OpenPmsDental.FormClearinghouseEdit";
		public const string ADDRESS_EXAMPLE="pms.example.com:8443";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			if(Environment.GetEnvironmentVariable(VARIABLE_STATE)!="1" || window!=WINDOW) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			OpenPmsDental.UI.ComboBox comboCommBridge=(OpenPmsDental.UI.ComboBox)Get(form,"comboCommBridge");
			comboCommBridge.Items.Clear();
			comboCommBridge.Items.Add("OpenPMS API",EclaimsCommBridge.OpenPmsApi);
			comboCommBridge.SelectedIndex=0;
			OpenPmsDental.UI.ComboBox comboFormat=(OpenPmsDental.UI.ComboBox)Get(form,"comboFormat");
			comboFormat.Items.Clear();
			comboFormat.Items.Add(nameof(ElectronicClaimFormat.x837D_5010_dental));
			comboFormat.SelectedIndex=0;
			((Control)Get(form,"textDescription")).Text="OpenPMS API";
			((Control)Get(form,"textISA05")).Text="ZZ";
			((Control)Get(form,"textISA07")).Text=OpenPmsApiClearinghouse.ReceiverQualifier;
			((Control)Get(form,"textISA08")).Text=OpenPmsApiClearinghouse.ReceiverId;
			((Control)Get(form,"textGS03")).Text=OpenPmsApiClearinghouse.ReceiverId;
			((Control)Get(form,"textISA15")).Text="P";
			Call(form,"MakeLabelApiConnection");
			Call(form,"ShowOpenPmsApi",true,OpenPmsApiClearinghouse.GetConnectionText(ADDRESS_EXAMPLE));
			//The line is made after FitGallery's 150% font pass: it takes the font of the line it stands in for, as LayoutManager gives it on screen.
			//The combo boxes' text is given the body font at the scale, as LayoutManager scales it on a 150% screen (SoftphoneWindowTests).
			((Control)Get(form,"_labelApiConnection")).Font=((Control)Get(form,"label12")).Font;
			string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
			if(textScale.Trim()!="") {
				float scale=float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
				comboCommBridge.Font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
				comboFormat.Font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
			}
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
