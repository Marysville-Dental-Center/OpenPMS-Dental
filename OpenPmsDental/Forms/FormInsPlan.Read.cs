// READS-INS, piece 2 (docs/port-notes/READS-INS.md): what Edit Insurance Plan reads, from the OpenPMS API or from the database (InsPlanEditData): once as it opens and once for a plan picked, how
// everything is now at the start of a Save, and a little at a click.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.SetupLists;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsDental {
	public partial class FormInsPlan {
		private const string TEXT_GONE="This plan was removed by another user and no longer exists.";
		///<summary>What the window was filled with: as it opened, or since a plan was picked.</summary>
		private InsPlanEditData _insPlanEditData=null!;
		///<summary>How the plan, the subscription and the coverage are now: read by TryReadNow for the checks that follow it.</summary>
		private InsPlanEditData? _insPlanEditDataNow;

		private InsPlanEditKeys GetKeys() {
			return new InsPlanEditKeys(_insPlan.PlanNum,_insSub?.InsSubNum??0,_patPlan?.PatPlanNum??0);
		}

		///<summary>Runs what reads something. False when the API gave no answer, which was shown.</summary>
		private bool TryRead(Action actionRead) {
			Cursor cursor=Cursor;
			Cursor=Cursors.WaitCursor;
			try {
				actionRead();
				return true;
			}
			catch(ApiException ex) {
				Cursor=cursor;
				TaskSideWindows.TellNoAnswer(this,ex,Lan.g(this,TEXT_GONE));
				return false;
			}
			finally {
				Cursor=cursor;
			}
		}

		///<summary>Reads what the window opens with. Through the API the rows it was opened on become what is stored now, for the caller too, who holds the same ones. False when there is nothing to show,
		///which was said.</summary>
		private bool ReadAtOpen() {
			if(!TryRead(() => _insPlanEditData=InsPlanEditData.Read(GetKeys()))) {
				return false;
			}
			if(!InsPlanEditData.IsOn()) {
				return true;
			}
			if(_insPlanEditData.Plan==null || (_insSub!=null && _insPlanEditData.Sub==null) || (_patPlan!=null && _insPlanEditData.PatPlan==null)) {
				TaskSideWindows.Tell(this,Lan.g(this,TEXT_GONE));
				return false;
			}
			SetupListRefusal.CopyColumns(_insPlanEditData.Plan,_insPlan);
			_insPlanOld=_insPlan.Copy();
			if(_insSub!=null) {
				SetupListRefusal.CopyColumns(_insPlanEditData.Sub!,_insSub);
			}
			if(_patPlan!=null) {
				SetupListRefusal.CopyColumns(_insPlanEditData.PatPlan!,_patPlan);
				_patPlanOld=_patPlan.Copy();
			}
			return true;
		}

		///<summary>Reads how everything is now, for the checks before a Save, a benefits request or a look at the log. False when there was no answer, which was shown: the window stays as it is.</summary>
		private bool TryReadNow() {
			return TryRead(() => _insPlanEditDataNow=InsPlanEditData.ReadNow(GetKeys()));
		}

		private void ShowAdjustments(IReadOnlyList<ClaimProc> listClaimProcs) {
			_arrayListAdj=new ArrayList(listClaimProcs.ToArray());
			listAdj.Items.Clear();
			foreach(ClaimProc claimProc in listClaimProcs) {
				listAdj.Items.Add(claimProc.ProcDate.ToShortDateString()+"       Ins Used:  "+claimProc.InsPayAmt.ToStringNetFx("F")+"       Ded Used:  "+claimProc.DedApplied.ToStringNetFx("F"));
			}
		}

		///<summary>After one was added, changed or deleted.</summary>
		private void RefreshAdjustments() {
			TryRead(() => ShowAdjustments(InsPlanEditData.GetAdjustments(GetKeys())));
		}

		private void ShowDateLastBenefitRequest(DateTime dateLast) {
			textElectBenLastDate.Text=dateLast.Year<1880 ? "" : dateLast.ToShortDateString();
		}

		///<summary>After a request was sent or looked at.</summary>
		private void RefreshDateLastBenefitRequest() {
			TryRead(() => ShowDateLastBenefitRequest(InsPlanEditData.GetDateLastBenefitRequest(GetKeys())));
		}

		private void ShowOtherSubscribers() {
			textLinkedNum.Text=_insPlanEditData.OtherSubscriptionCount.ToString();
			comboLinked.Visible=!_insPlanEditData.HasMoreSubscribers;
			butOtherSubscribers.Visible=_insPlanEditData.HasMoreSubscribers;
			if(_insPlanEditData.HasMoreSubscribers) {
				LayoutManager.MoveLocation(butOtherSubscribers,comboLinked.Location);
				return;
			}
			comboLinked.Items.Clear();
			comboLinked.Items.AddList(_insPlanEditData.OtherSubscribers.ToArray());
			if(_insPlanEditData.OtherSubscribers.Count>0) {
				comboLinked.SelectedIndex=0;
			}
		}
	}
}
