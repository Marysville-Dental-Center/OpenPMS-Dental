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
	public partial class UserControlEnterpriseAppts:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlEnterpriseAppts() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillEnterpriseAppts() {
			checkEnterpriseApptList.Checked=PrefC.GetBool(PrefName.EnterpriseApptList);
			checkEnterpriseNoneApptViewDefaultDisabled.Checked=PrefC.GetBool(PrefName.EnterpriseNoneApptViewDefaultDisabled);
			checkEnterpriseHygProcUsePriProvFee.Checked=PrefC.GetBool(PrefName.EnterpriseHygProcUsePriProvFee);
		}

		public bool SaveEnterpriseAppts() {
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseApptList,checkEnterpriseApptList.Checked,checkEnterpriseApptList.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseNoneApptViewDefaultDisabled,checkEnterpriseNoneApptViewDefaultDisabled.Checked,
				checkEnterpriseNoneApptViewDefaultDisabled.Text,() => DataValid.SetInvalid(InvalidType.Views));
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseHygProcUsePriProvFee,checkEnterpriseHygProcUsePriProvFee.Checked,checkEnterpriseHygProcUsePriProvFee.Text);
		}
		#endregion Methods - Public
	}
}
