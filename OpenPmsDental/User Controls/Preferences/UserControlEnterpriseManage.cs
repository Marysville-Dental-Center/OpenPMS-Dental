using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlEnterpriseManage:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlEnterpriseManage() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillEnterpriseManage() {
			checkEraRefreshOnLoad.Checked=PrefC.GetBool(PrefName.EraRefreshOnLoad);
			checkEraStrictClaimMatching.Checked=PrefC.GetBool(PrefName.EraStrictClaimMatching);
			checkEraShowStatusAndClinic.Checked=PrefC.GetBool(PrefName.EraShowStatusAndClinic);
			checkEnterpriseManualRefreshMainTaskLists.Checked=PrefC.GetBool(PrefName.EnterpriseManualRefreshMainTaskLists);
		}

		public bool SaveEnterpriseManage() {
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.EraRefreshOnLoad,checkEraRefreshOnLoad.Checked,checkEraRefreshOnLoad.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EraStrictClaimMatching,checkEraStrictClaimMatching.Checked,checkEraStrictClaimMatching.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EraShowStatusAndClinic,checkEraShowStatusAndClinic.Checked,checkEraShowStatusAndClinic.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseManualRefreshMainTaskLists,checkEnterpriseManualRefreshMainTaskLists.Checked,checkEnterpriseManualRefreshMainTaskLists.Text);
		}
		#endregion Methods - Public
	}
}
