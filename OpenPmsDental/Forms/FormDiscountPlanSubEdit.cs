using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class FormDiscountPlanSubEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public DiscountPlan DiscountPlanCur;
		public long PatNum;
		///<summary>The discount sub being edited. Will be null when dropped.</summary>
		public DiscountPlanSub DiscountPlanSubCur;
		///<summary>As the window read it, for the save through the API; null for a new one.</summary>
		private DiscountPlanSub _discountPlanSubRead;

		public FormDiscountPlanSubEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<DiscountPlanSub>(textSubNote,nameof(DiscountPlanSub.SubNote));
			_textLimits.Set<DiscountPlan>(textPlanNote,nameof(DiscountPlan.PlanNote));
			Lan.F(this);
		}

		private void FormDiscountPlanSubEdit_Load(object sender,EventArgs e) {
			if(DiscountPlanSubCur!=null && IsReadThroughApi) {
				Reads_Open();
				return;
			}
			if(DiscountPlanSubCur!=null) {
				DiscountPlanCur=DiscountPlans.GetPlan(DiscountPlanSubCur.DiscountPlanNum);
				PatNum=DiscountPlanSubCur.PatNum;
				_discountPlanSubRead=DiscountPlanSubCur.Copy();
				FillForm();
				return;
			}
			//New DiscountPlanSub.
			DiscountPlanSubCur=new DiscountPlanSub();
			DiscountPlanSubCur.IsNew=true;
			DiscountPlanSubCur.DiscountPlanNum=DiscountPlanCur.DiscountPlanNum;
			DiscountPlanSubCur.PatNum=PatNum;
			FillForm();
		}

		private void FillForm() {
			if(DiscountPlanCur!=null) {
				textDescript.Text=DiscountPlanCur.Description;
				textFeeSched.Text=FeeScheds.GetFirstOrDefault(x => x.FeeSchedNum==DiscountPlanCur.FeeSchedNum,true)?.Description??"";
				textAdjustmentType.Text=DiscountPlans.GetAdjTypeName(DiscountPlanCur);
				textPlanNote.Text=DiscountPlanCur.PlanNote;
				//FormDiscountPlanEdit.cs also uses InsPlanEdit permission for access, DiscountPlanEdit permission is marked as audit trail only.
				if(!Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {
					textPlanNote.Enabled=false;
				}
				textPlanNum.Text=DiscountPlanCur.DiscountPlanNum.ToString();
			}
			if(DiscountPlanSubCur==null) {
				return;
			}
			//Existing DiscountPlanSubCur.
			textName.Text=PatientName??Patients.GetLim(DiscountPlanSubCur.PatNum).GetNameLF();
			if(DiscountPlanSubCur.DateEffective.Year < 1880) {
				textDateEffective.Text="";
			}
			else {
				textDateEffective.Text=DiscountPlanSubCur.DateEffective.ToShortDateString();
			}
			if(DiscountPlanSubCur.DateTerm.Year< 1880) {
				textDateTerm.Text="";
			}
			else {
				textDateTerm.Text=DiscountPlanSubCur.DateTerm.ToShortDateString();
			}
			textSubNote.Text=DiscountPlanSubCur.SubNote;
		}

		private void butDiscountPlans_Click(object sender,EventArgs e) {
			using FormDiscountPlans formDiscountPlans=new FormDiscountPlans();
			formDiscountPlans.DiscountPlanSelected=DiscountPlanCur;
			formDiscountPlans.IsSelectionMode=true;
			if(formDiscountPlans.ShowDialog()==DialogResult.OK) {
				DiscountPlanCur=formDiscountPlans.DiscountPlanSelected;
				FillForm();
			}
		}

		private void butDrop_Click(object sender,EventArgs e) {
			if(DiscountPlanSubCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(MsgBoxButtons.OKCancel,"Drop Discount Plan?")) {
				return;
			}
			bool isNoteKept=!string.IsNullOrWhiteSpace(textSubNote.Text) && MsgBox.Show(MsgBoxButtons.YesNo,Lan.g("Commlogs","Save Subscriber Note to Commlog?"));
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<DiscountPlanSub>(_discountPlanSubRead).Begin();
				if(!InsuranceL.TrySave(() => DiscountPlanCalls.DropSub(DiscountPlanSubCur.DiscountSubNum,isNoteKept,textSubNote.Text))) {
					return;
				}
				DiscountPlanSubCur=null;
				DialogResult=DialogResult.OK;
				return;
			}
			if(isNoteKept) {
				Commlog commlog=new Commlog();
				commlog.PatNum=DiscountPlanSubCur.PatNum;
				commlog.CommDateTime=DateTime.Now;
				commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
				commlog.Note=Lans.g("Commlogs","Subscriber note from dropped discount plan, saved copy")+": ";
				commlog.Note+=textSubNote.Text;
				commlog.UserNum=Security.CurUser.UserNum;
				if(!SetupListsL.TrySave(() => Commlogs.Insert(commlog,CommlogOrigin.DiscountPlan))) {
					return;//the plan stays while its note is not kept
				}
			}
			DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts(new List<DiscountPlanSub>{ DiscountPlanSubCur },true);
			DiscountPlanSubs.Delete(DiscountPlanSubCur.DiscountSubNum);
			string logText=Lan.g(this,"The discount plan")+" "+DiscountPlanCur.Description+" "+Lan.g(this,"was dropped.");
			SecurityLogs.MakeLogEntry(EnumPermType.DiscountPlanAddDrop,DiscountPlanSubCur.PatNum,logText);
			DiscountPlanSubCur=null;
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDateEffective.IsValid() || !textDateTerm.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			DiscountPlanSubCur.DateEffective=PIn.Date(textDateEffective.Text);
			DiscountPlanSubCur.DateTerm=PIn.Date(textDateTerm.Text);
			DiscountPlanSubCur.DiscountPlanNum=DiscountPlanCur.DiscountPlanNum;
			if(DiscountPlanSubCur.DiscountPlanNum==0) {//some customers have been getting discountplansub rows with a discountplannum of 0, this should never happen.
				MsgBox.Show(this,"Invald plan. Please select another plan.");
				return;
			}
			DiscountPlanSubCur.SubNote=textSubNote.Text;
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				DiscountPlanSubCur.PatNum=PatNum;
				string planNote=DiscountPlanCur.PlanNote==textPlanNote.Text ? null : textPlanNote.Text;
				if(!InsuranceL.TrySave(() => DiscountPlanCalls.SaveSub(DiscountPlanSubCur,planNote,_discountPlanSubRead,DiscountPlanCur.PlanNote))) {
					return;
				}
				DiscountPlanCur.PlanNote=textPlanNote.Text;
				DialogResult=DialogResult.OK;
				return;
			}
			DiscountPlanSub discountPlanSub=DiscountPlanSubs.GetSubForPat(PatNum);
			if(discountPlanSub!=null) {
				DiscountPlanSubs.Update(DiscountPlanSubCur);
				if(discountPlanSub.DiscountPlanNum!=DiscountPlanSubCur.DiscountPlanNum) {
					string logText=Lan.g(this,"The discount plan changed to")+" "+DiscountPlanCur.Description+".";
					SecurityLogs.MakeLogEntry(EnumPermType.DiscountPlanAddDrop,DiscountPlanSubCur.PatNum,logText);
				}
			}
			else {
				DiscountPlanSubs.Insert(DiscountPlanSubCur);
				DiscountPlanSubCur.IsNew=false;//in memory object is used outside this form
				string logText=Lan.g(this,"The discount plan")+" "+DiscountPlanCur.Description+" "+Lan.g(this,"was added.");
				SecurityLogs.MakeLogEntry(EnumPermType.DiscountPlanAddDrop,DiscountPlanSubCur.PatNum,logText);
			}
			DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts(new List<DiscountPlanSub>{ DiscountPlanSubCur });
			if(DiscountPlanCur!=null && DiscountPlanCur.PlanNote!=textPlanNote.Text) {
				string logText=Lan.g(this, "Discount plan: ")+DiscountPlanCur.Description + Lan.g(this," plan note changed from \"") + DiscountPlanCur.PlanNote + Lan.g(this,"\" to \"") + textPlanNote.Text +"\"";
				DiscountPlanCur.PlanNote=textPlanNote.Text;
				DiscountPlans.Update(DiscountPlanCur);
				SecurityLogs.MakeLogEntry(EnumPermType.DiscountPlanEdit,DiscountPlanSubCur.PatNum,logText);
			}
			DialogResult=DialogResult.OK;
		}

	}
}