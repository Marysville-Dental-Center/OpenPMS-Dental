// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S2 and S3): Edit Insurance Plan's Save as one request to the OpenPMS API, and new insurance taken back. The
// window asks and checks what it always did; which plan is written, the logs, the estimates and the appointments are the API's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class FormInsPlan {
		///<summary>The questions of this Save that the user answered with Yes, by the API's code: the API does not ask them again.</summary>
		private readonly Dictionary<string,string> _dictAnswers=new Dictionary<string,string>(StringComparer.Ordinal);
		///<summary>The carrier typed that does not exist yet: the API makes it with the save.</summary>
		private Carrier? _carrierTyped;
		///<summary>With IsNewPatPlan: addSuperFamilyInsurance wrote the audit entry of the new coverage, one for the family.</summary>
		public bool IsCoverageLogged;
		///<summary>"Blank Plan" was chosen last: the window shows the plan it opened on as an empty one.</summary>
		private bool _isBlankPlan;
		private InsPlanEditResult? _insPlanEditResult;
		///<summary>The plan of this window's last Save when that got no answer, or stopped part way: it may be stored, in whole or in part. Null otherwise.</summary>
		private InsPlan? _insPlanUnanswered;
		///<summary>What was changed in the window since that Save.</summary>
		private UnsavedEditWatch? _unsavedEditWatchUnanswered;

		///<summary>Whether a new carrier, employer or fee schedule is left to the API, which makes it with the save.</summary>
		private static bool IsMadeByTheApi(bool isSaving) {
			return isSaving && InsuranceCalls.IsOn();
		}

		///<summary>Saves what the window shows; every check and question of the window is done. False when it was refused, which was shown: the window stays open, and
		///Save can be pressed again.</summary>
		private bool SaveRouted() {
			InsPlanEditRequest request=new InsPlanEditRequest();
			request.Plan=_insPlan;
			request.PlanOriginal=_insPlanOriginal;
			if(_insPlan.PlanNum==_insPlanOld.PlanNum) {//After "Blank Plan" _insPlanOriginal is empty, and the plan stored is the one the window opened on.
				request.PlanOriginal=_insPlanOld;
			}
			request.Sub=_insSub;
			request.SubOld=_insSubOld;
			if(_patPlan!=null) {
				_patPlan.Ordinal=(byte)Math.Clamp(PIn.Int(textOrdinal.Text),1,byte.MaxValue);
				_patPlan.IsPending=checkIsPending.Checked;
				_patPlan.Relationship=(Relat)comboRelationship.SelectedIndex;
				_patPlan.PatID=textPatID.Text;
			}
			request.PatPlan=_patPlan;
			request.PatPlanOld=_patPlanOld;
			request.ListBenefits=_listBenefits;
			request.ListBenefitsOriginal=_listBenefitsOld;
			request.ListSubstitutionLinks=_listSubstitutionLinks;
			request.ListSubstitutionLinksOriginal=_listSubstitutionLinksOld;
			request.CarrierTyped=_carrierTyped;
			request.CarrierNumShown=_carrier.CarrierNum;
			request.IsBlankPlan=_isBlankPlan && !IsNewPlan;//a new plan is an empty one
			request.EmployerName=textEmployer.Text;
			if(PIn.Date(textDateLastVerifiedBenefits.Text).Date!=_dateTimeInsPlanLastVerified.Date) {
				request.DateBenefitsVerified=PIn.Date(textDateLastVerifiedBenefits.Text);
			}
			if(_patPlan!=null && PIn.Date(textDateLastVerifiedPatPlan.Text).Date!=_dateTimePatPlanLastVerified.Date) {
				request.DateEligibilityVerified=PIn.Date(textDateLastVerifiedPatPlan.Text);
			}
			request.IsNewPlan=IsNewPlan;
			request.IsNewPatPlan=IsNewPatPlan;
			request.IsCoverageLogged=IsCoverageLogged;
			request.IsForAll=radioChangeAll.Checked;
			request.HasInsHist=_didAddInsHistCP;
			request.CanEditPlan=Security.IsAuthorized(EnumPermType.InsPlanEdit,true);
			request.Answers=_dictAnswers;
			if(!TrySaveRouted(request.Plan,x => InsPlanEditCalls.Save(request,x),InsPlanEditCalls.IsForMany(request) ? Lan.g(this,"Changing the plan for all its subscribers. This can take some minutes...") : "")) {
				return false;
			}
			TellSavedRouted();
			return true;
		}

		///<summary>funcSave gets what puts a question of the API to the user. textWaiting: for a save that can take minutes, the words of the window that is shown meanwhile; "" for any other.</summary>
		private bool TrySaveRouted(InsPlan insPlan,Func<Func<ApiQuestion,bool>,InsPlanEditResult> funcSave,string textWaiting) {
			Cursor=Cursors.WaitCursor;
			try {
				_insPlanEditResult=textWaiting=="" ? funcSave(InsuranceL.Ask) : SaveWaiting(funcSave,textWaiting);
				_insPlanUnanswered=null;
				return true;
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				bool isUnanswered=(_insPlanUnanswered!=null || ex.IsMaybeDone) && InsPlanEditCalls.IsUnanswered(insPlan,isBefore:_insPlanUnanswered!=null);
				if(isUnanswered && _insPlanUnanswered==null) {
					_unsavedEditWatchUnanswered??=UnsavedEditWatch.Attach(this,nameof(butSave),nameof(butHistoryElect),nameof(butAudit),nameof(butAuditPat),nameof(butLabel));
					_unsavedEditWatchUnanswered.MarkUnchanged();
				}
				_insPlanUnanswered=isUnanswered ? insPlan : null;
				InsuranceL.ShowRefusal(ex,isUnanswered ? Lan.g(this,"It is not known whether your changes are saved. Press Save again: the same save is finished then, and nothing is done twice.") : "");
				return false;
			}
			finally {
				Cursor=Cursors.Default;
			}
		}

		///<summary>Beside the window's thread, under the progress window when it takes longer than a moment. It can't be stopped: the API would go on. Throws as funcSave.</summary>
		private InsPlanEditResult SaveWaiting(Func<Func<ApiQuestion,bool>,InsPlanEditResult> funcSave,string textWaiting) {
			InsPlanEditResult? insPlanEditResult=null;
			_=Handle;//Invoke needs it
			ProgressWin progressWin=new ProgressWin {
				ShowCancelButton=false,
				ShowDelayMS=ApiListWindow.MS_WITHOUT_WINDOW,
				StartingMessage=textWaiting,
				StopNotAllowedMessage=Lan.g(this,"This can't be stopped: the plan is being changed. It ends by itself."),
				ActionMain=() => insPlanEditResult=funcSave(x => (bool)Invoke(new Func<bool>(() => InsuranceL.Ask(x)))),
			};
			progressWin.ShowDialog();
			return insPlanEditResult!;
		}

		///<summary>At the start of Save, before any check: a Save without an answer may be stored, so the checks would take the window's own work for somebody else's. That one is sent once more, as it was: nothing
		///is saved twice, and one that stopped part way is finished. True when this Save is done with it: the window closes, or the reason was shown.</summary>
		private bool FinishUnansweredRouted() {
			if(_insPlanUnanswered==null) {
				return false;
			}
			InsPlanEditRequest request=new InsPlanEditRequest { Plan=_insPlanUnanswered,Sub=_insSub,PatPlan=_patPlan };
			if(!TrySaveRouted(request.Plan,x => InsPlanEditCalls.SaveAgain(request,x),Lan.g(this,"Finishing the last save of the plan. This can take some minutes..."))) {
				return true;
			}
			TellSavedRouted();
			if(_unsavedEditWatchUnanswered!.IsChanged) {
				TaskSideWindows.Tell(this,Lan.g(this,"Your first Save is stored now. What you changed after it is not: please open the plan again and enter those changes once more."));
			}
			DialogResult=DialogResult.OK;
			return true;
		}

		private void TellSavedRouted() {
			DataValid.SetInvalidNoSignal(InvalidType.Carriers,InvalidType.Employers,InvalidType.FeeScheds);//what the save can have made
			if(_insPlanEditResult!.ListWarnings.Count>0) {
				MessageBox.Show(this,string.Join("\r\n",_insPlanEditResult.ListWarnings));
			}
		}

		///<summary>New primary coverage of a plan with a billing type of its own gave it to the patient, which the API says only when it was another one. It is saved and
		///logged there; the automation is this computer's.</summary>
		private void AfterBillingTypeSetRouted() {
			if(_insPlanEditResult==null || _insPlanEditResult.BillingType==0 || _patPlan==null) {
				return;
			}
			AutomationL.Trigger(EnumAutomationTrigger.BillingTypeSet,null,_patPlan.PatNum);//the last call: it may leave the window in a closing limbo
		}

		///<summary>The user cancelled new insurance.</summary>
		private void CancelNewRouted() {
			if(_patPlan==null || (!IsNewPlan && !IsNewPatPlan)) {
				return;
			}
			if(_insPlanUnanswered!=null) {
				TaskSideWindows.Tell(this,Lan.g(this,"The last save got no answer: this insurance may have been stored. Look at the Family module."));
			}
			try {
				InsPlanEditCalls.CancelNew(_patPlan.PatPlanNum,IsNewPlan);
			}
			catch(ApplicationException ex) {
				//The API kept it and wrote so. Why, in the words of the program's own checks, unless they find nothing.
				try {
					if(IsNewPlan && !InsPlanEditData.IsOn()) {
						InsSubs.ThrowIfInUse(_insSub.InsSubNum);
						InsPlans.ThrowIfCannotDelete(_insPlanOld.PlanNum,canDeleteInsSub:false);
					}
				}
				catch(ApplicationException exCheck) {
					MessageBox.Show(exCheck.Message);
					return;
				}
				InsuranceL.ShowRefusal(ex);
			}
		}
	}
}
