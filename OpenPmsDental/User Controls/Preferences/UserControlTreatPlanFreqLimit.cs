using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlTreatPlanFreqLimit:UserControl,IPrefsPage {

		#region Fields - Private
		private string _insHistPerioScalingCodeShown;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlTreatPlanFreqLimit() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void butInsHistPerioScalingCode_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			if(formProcCodes.ShowDialog()!=DialogResult.OK) {
				return;
			}
			textInsHistPerioScalingCode.Text=ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected,doThrowIfMissing:false);
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>The lists of codes and what the page calls them.</summary>
		private (PrefName PrefName_,Control TextBox,Control Label)[] GetCodeLists() {
			return new (PrefName,Control,Control)[] {
				(PrefName.DiscountPlanExamCodes,textDiscountExamCodes,labelDiscountExamFreq),
				(PrefName.DiscountPlanProphyCodes,textDiscountProphyCodes,labelDiscountProphyFreq),
				(PrefName.DiscountPlanFluorideCodes,textDiscountFluorideCodes,labelDiscountFluorideFreq),
				(PrefName.DiscountPlanPerioCodes,textDiscountPerioCodes,labelDiscountPerioFreq),
				(PrefName.DiscountPlanLimitedCodes,textDiscountLimitedCodes,labelDiscountLimitedFreq),
				(PrefName.DiscountPlanXrayCodes,textDiscountXrayCodes,labelDiscountXrayFreq),
				(PrefName.DiscountPlanPACodes,textDiscountPACodes,labelDiscountPAFreq),
			};
		}

		///<summary>The codes of a list that the practice does not have.</summary>
		private static List<string> GetCodesInvalid(string procCodes) {
			return procCodes.Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Where(x => !ProcedureCodes.GetContainsKey(x)).ToList();
		}

		///<summary>ODOPTS: InsHistPerioScalingCode, one code of the Insurance History window's list, or blank. False when the typed code is not one.</summary>
		private bool TryGetInsHistPerioScalingCode(out string procCode) {
			procCode=textInsHistPerioScalingCode.Text.Trim();
			if(procCode=="") {
				return true;
			}
			string procCodeListed=InsHistCategories.FindProcCode(procCode);
			if(procCodeListed=="") {
				return false;
			}
			procCode=procCodeListed;
			return true;
		}

		private bool SaveInsHistPerioScalingCode(string procCode) {
			string procCodeOld=InsHistCategories.GetPerioScalingCodeSetting();
			if(!InsHistCategories.SetPerioScalingCodeSetting(procCode)) {
				return false;
			}
			OdOptions.LogChange(EnumPermType.Setup,"Insurance History perio scaling procedure code",InsHistCategories.PREF_PERIO_SCALING_CODE,procCodeOld,
				procCode);
			return true;
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillTreatPlanFreqLimit() {
			checkFrequency.Checked=PrefC.GetBool(PrefName.InsChecksFrequency);
			//ODOPTS: Open Dental's InsHistPerioScalingCode, read by name (blank when the row is missing).
			textInsHistPerioScalingCode.Text=InsHistCategories.GetPerioScalingCodeSetting();
			#region Discount Plan Frequency Codes
			textDiscountExamCodes.Text=PrefC.GetString(PrefName.DiscountPlanExamCodes);
			textDiscountFluorideCodes.Text=PrefC.GetString(PrefName.DiscountPlanFluorideCodes);
			textDiscountLimitedCodes.Text=PrefC.GetString(PrefName.DiscountPlanLimitedCodes);
			textDiscountPACodes.Text=PrefC.GetString(PrefName.DiscountPlanPACodes);
			textDiscountPerioCodes.Text=PrefC.GetString(PrefName.DiscountPlanPerioCodes);
			textDiscountProphyCodes.Text=PrefC.GetString(PrefName.DiscountPlanProphyCodes);
			textDiscountXrayCodes.Text=PrefC.GetString(PrefName.DiscountPlanXrayCodes);
			#endregion
		}

		public bool SaveTreatPlanFreqLimit() {
			string errorMessage="";
			if(!TryGetInsHistPerioScalingCode(out string procCode) && textInsHistPerioScalingCode.Text!=_insHistPerioScalingCodeShown) {
				errorMessage+="\r\n  - "+labelInsHistPerioScalingCode.Text+": '"+procCode+"'";
			}
			foreach((PrefName prefName,Control textBox,Control label) in GetCodeLists()) {
				List<string> listProcCodesInvalid=GetCodesInvalid(textBox.Text);
				if(listProcCodesInvalid.Count>0 && textBox.Text!=EditedPrefs.GetShown(prefName)) {
					errorMessage+="\r\n  - "+label.Text+": "+string.Join(",",listProcCodesInvalid.Select(x => "'"+x+"'"));
				}
			}
			//Asked before anything of the page is written. A list that was wrong already and was not touched is not asked about.
			if(errorMessage!="" && !MsgBox.Show(MsgBoxButtons.YesNo,Lan.g(this,"These lists have procedure codes that do not exist:")+"\r\n"+errorMessage+"\r\n\r\n"
				+Lan.g(this,"Save everything but these lists? They stay as they were.")))
			{
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.InsChecksFrequency,checkFrequency.Checked,checkFrequency.Text);
			if(EditedPrefs.IsRecording) {
				_insHistPerioScalingCodeShown=textInsHistPerioScalingCode.Text;
			}
			if(TryGetInsHistPerioScalingCode(out string procCode) || EditedPrefs.IsRecording) {
				Changed|=EditedPrefs.Save(InsHistCategories.PREF_PERIO_SCALING_CODE,procCode,() => InsHistCategories.GetPerioScalingCodeSetting(),
					() => SaveInsHistPerioScalingCode(procCode),labelInsHistPerioScalingCode.Text);
			}
			foreach((PrefName prefName,Control textBox,Control label) in GetCodeLists()) {
				if(EditedPrefs.IsRecording || GetCodesInvalid(textBox.Text).Count==0) {
					Changed|=EditedPrefs.UpdateString(prefName,textBox.Text,label.Text);
				}
			}
		}
		#endregion Methods - Public
	}
}
