// READS-ORTHO, part 2 (docs/port-notes/READS-ORTHO.md): two people in one ortho case. saveOrthoCase takes the whole case with its schedule, and the version of the case's row does not change with the schedule.
// So the case is read once more just before the save: what this user did not touch goes as it is stored now, and what both changed is refused.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>What a save of Edit Ortho Case sends of the case and its schedule. Amounts are to the cent.</summary>
	public sealed class OrthoCaseTerms {
		public decimal Fee { get; private set; }
		public decimal FeeInsPrimary { get; private set; }
		public decimal FeeInsSecondary { get; private set; }
		public decimal FeePat { get; private set; }
		public decimal BandingAmount { get; private set; }
		public decimal AllVisitsAmount { get; private set; }
		public decimal VisitAmount { get; private set; }
		public decimal DebondAmount { get; private set; }
		public DateTime DateDebondExpected { get; private set; }
		///<summary>They follow each other: the procedure has a date, and a transfer has no procedure.</summary>
		public (bool isTransfer,long procNum,DateTime date) Banding { get; private set; }

		///<summary>As it is stored.</summary>
		public static OrthoCaseTerms Of(OrthoCaseEditData orthoCaseEditData) {
			OrthoSchedule orthoSchedule=orthoCaseEditData.OrthoSchedule;
			return Of(orthoCaseEditData.OrthoCase,new OrthoCaseSave { BandingAmount=orthoSchedule.BandingAmount,VisitAmount=orthoSchedule.VisitAmount,DebondAmount=orthoSchedule.DebondAmount,
				AllVisitsAmount=orthoCaseEditData.OrthoCase.Fee-orthoSchedule.BandingAmount-orthoSchedule.DebondAmount,//is not stored: the window shows it so
				BandingProcNum=orthoCaseEditData.OrthoCase.IsTransfer ? 0 : orthoCaseEditData.GetFirst(OrthoProcType.Banding)?.Procedure.ProcNum??0 });
		}

		///<summary>As the window would save it.</summary>
		public static OrthoCaseTerms Of(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) {
			return new OrthoCaseTerms { Fee=ToMoney(orthoCase.Fee),FeeInsPrimary=ToMoney(orthoCase.FeeInsPrimary),FeeInsSecondary=ToMoney(orthoCase.FeeInsSecondary),FeePat=ToMoney(orthoCase.FeePat),
				BandingAmount=ToMoney(orthoCaseSave.BandingAmount),AllVisitsAmount=ToMoney(orthoCaseSave.AllVisitsAmount),VisitAmount=ToMoney(orthoCaseSave.VisitAmount),DebondAmount=ToMoney(orthoCaseSave.DebondAmount),
				DateDebondExpected=orthoCase.DebondDateExpected.Date,Banding=(orthoCase.IsTransfer,orthoCaseSave.BandingProcNum,orthoCase.BandingDate.Date) };
		}

		private void CopyInto(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) {
			(orthoCase.Fee,orthoCase.FeeInsPrimary,orthoCase.FeeInsSecondary,orthoCase.FeePat)=((double)Fee,(double)FeeInsPrimary,(double)FeeInsSecondary,(double)FeePat);
			(orthoCaseSave.BandingAmount,orthoCaseSave.AllVisitsAmount,orthoCaseSave.VisitAmount,orthoCaseSave.DebondAmount)=((double)BandingAmount,(double)AllVisitsAmount,(double)VisitAmount,(double)DebondAmount);
			orthoCase.DebondDateExpected=DateDebondExpected;
			(orthoCase.IsTransfer,orthoCaseSave.BandingProcNum,orthoCase.BandingDate)=Banding;
		}

		///<summary>The rules of the window's own check that amounts of two people can break.</summary>
		private bool IsAddingUp() {
			return FeeInsPrimary+FeeInsSecondary+FeePat==Fee && BandingAmount+AllVisitsAmount+DebondAmount==Fee && VisitAmount<=AllVisitsAmount;
		}

		///<summary>Puts into orthoCase and orthoCaseSave, which have what the window would save, what is stored now wherever this user changed nothing. Throws ApiPreconditionFailedException, with the names of
		///the fields, when somebody else changed the same, closed the case, or changed amounts that do not add up with this user's: the two are not changed then.</summary>
		///<param name="known">As the window read it, or as its own last save left it.</param>
		///<param name="shown">What the window would have saved then, before anybody typed: by it is seen what was typed.</param>
		///<param name="unanswered">An earlier save of the window of which nobody knows whether it was done: what was typed then, and what was sent. A field that is stored as it was typed and sent is this window's own.</param>
		public static void Merge(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave,OrthoCaseTerms shown,OrthoCaseState known,OrthoCaseState stored,(OrthoCaseTerms typed,OrthoCaseTerms sent)? unanswered=null) {
			OrthoCaseTerms typed=Of(orthoCase,orthoCaseSave);
			List<string> listElsewhere=new List<string>();
			if(stored.IsActive!=known.IsActive) {
				listElsewhere.Add(stored.IsActive ? "opened again" : "closed");
			}
			bool isAmountTyped=false;
			bool isAmountElsewhere=false;
			T Pick<T>(Func<OrthoCaseTerms,T> funcGet,string words) where T:notnull {
				(T valueTyped,T valueStored)=(funcGet(typed),funcGet(stored.Terms));
				bool isOwn=unanswered!=null && valueStored.Equals(funcGet(unanswered.Value.sent)) && valueStored.Equals(funcGet(unanswered.Value.typed));//what was sent only because somebody else had stored it stays theirs
				bool isTyped=!valueTyped.Equals(funcGet(isOwn ? unanswered!.Value.typed : shown));
				bool isElsewhere=!isOwn && !valueStored.Equals(funcGet(known.Terms));
				if(isTyped && isElsewhere && !valueTyped.Equals(valueStored)) {
					listElsewhere.Add(words);
				}
				if(typeof(T)==typeof(decimal)) {
					isAmountTyped|=isTyped;
					isAmountElsewhere|=isElsewhere;
				}
				return isTyped ? valueTyped : valueStored;
			}
			OrthoCaseTerms merged=new OrthoCaseTerms { Fee=Pick(x => x.Fee,"fee"),FeeInsPrimary=Pick(x => x.FeeInsPrimary,"primary insurance"),FeeInsSecondary=Pick(x => x.FeeInsSecondary,"secondary insurance"),
				FeePat=Pick(x => x.FeePat,"patient portion"),BandingAmount=Pick(x => x.BandingAmount,"banding amount"),AllVisitsAmount=Pick(x => x.AllVisitsAmount,"all visits amount"),
				VisitAmount=Pick(x => x.VisitAmount,"amount per visit"),DebondAmount=Pick(x => x.DebondAmount,"debond amount"),DateDebondExpected=Pick(x => x.DateDebondExpected,"expected debond date"),
				Banding=Pick(x => x.Banding,"banding") };
			if(orthoCaseSave.PayPlanNum!=0 && stored.PayPlanNum!=known.PayPlanNum && stored.PayPlanNum!=0 && stored.PayPlanNum!=orthoCaseSave.PayPlanNum) {
				listElsewhere.Add("payment plan");
			}
			if(listElsewhere.Count==0 && isAmountTyped && isAmountElsewhere && !merged.IsAddingUp()) {
				listElsewhere.Add("amounts, which do not add up with yours");
			}
			if(listElsewhere.Count>0) {
				throw PatientCalls.MakeChangedElsewhere(ApiOperations.SaveOrthoCase,"ortho case",listElsewhere);
			}
			merged.CopyInto(orthoCase,orthoCaseSave);
		}

		///<summary>What a window knows of its case after a save of its own. typed: what the window had; sent: with what others had changed; left: as it is stored now. A field that was sent for somebody else stays as the
		///window shows it, so that the stored one counts as theirs.</summary>
		public static OrthoCaseTerms GetKnown(OrthoCaseTerms typed,OrthoCaseTerms sent,OrthoCaseTerms left) {
			T Pick<T>(Func<OrthoCaseTerms,T> funcGet) where T:notnull => funcGet(funcGet(sent).Equals(funcGet(typed)) ? left : typed);
			return new OrthoCaseTerms { Fee=Pick(x => x.Fee),FeeInsPrimary=Pick(x => x.FeeInsPrimary),FeeInsSecondary=Pick(x => x.FeeInsSecondary),FeePat=Pick(x => x.FeePat),BandingAmount=Pick(x => x.BandingAmount),
				AllVisitsAmount=Pick(x => x.AllVisitsAmount),VisitAmount=Pick(x => x.VisitAmount),DebondAmount=Pick(x => x.DebondAmount),DateDebondExpected=Pick(x => x.DateDebondExpected),Banding=Pick(x => x.Banding) };
		}

		///<summary>To cents, as the API rounds.</summary>
		private static decimal ToMoney(double money) {
			return Math.Round((decimal)money,2,MidpointRounding.AwayFromZero);
		}

		///<summary>Whether a save of the one would be the save of the other.</summary>
		public bool IsSame(OrthoCaseTerms terms) {
			return (Fee,FeeInsPrimary,FeeInsSecondary,FeePat,BandingAmount,AllVisitsAmount)==(terms.Fee,terms.FeeInsPrimary,terms.FeeInsSecondary,terms.FeePat,terms.BandingAmount,terms.AllVisitsAmount)
				&& (VisitAmount,DebondAmount,DateDebondExpected,Banding)==(terms.VisitAmount,terms.DebondAmount,terms.DateDebondExpected,terms.Banding);
		}
	}

	///<summary>A stored case as a save can leave it.</summary>
	public sealed class OrthoCaseState {
		public OrthoCaseTerms Terms { get; }
		public bool IsActive { get; }
		///<summary>0 for none.</summary>
		public long PayPlanNum { get; }

		public OrthoCaseState(OrthoCaseTerms terms,bool isActive,long payPlanNum) {
			Terms=terms;
			IsActive=isActive;
			PayPlanNum=payPlanNum;
		}

		public static OrthoCaseState Of(OrthoCaseEditData orthoCaseEditData) {
			return new OrthoCaseState(OrthoCaseTerms.Of(orthoCaseEditData),orthoCaseEditData.OrthoCase.IsActive,orthoCaseEditData.PayPlanNum);
		}

		public bool IsSame(OrthoCaseState orthoCaseState) {
			return IsActive==orthoCaseState.IsActive && PayPlanNum==orthoCaseState.PayPlanNum && Terms.IsSame(orthoCaseState.Terms);
		}
	}

	///<summary>The saves of one Edit Ortho Case window of a stored case.</summary>
	public sealed class OrthoCaseSaver {
		///<summary>A save that got no answer: as it was sent, and what the window had then.</summary>
		private sealed class Unanswered {
			public readonly OrthoCase OrthoCase;
			public readonly OrthoCaseSave OrthoCaseSave;
			public readonly string RowETag;
			public readonly OrthoCaseTerms Typed;
			public readonly string Commands;
			///<summary>As the case was stored when this save was made of it.</summary>
			public readonly OrthoCaseState Before;

			public Unanswered(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave,string rowETag,OrthoCaseTerms typed,string commands,OrthoCaseState before) {
				OrthoCase=orthoCase;
				OrthoCaseSave=orthoCaseSave;
				RowETag=rowETag;
				Typed=typed;
				Commands=commands;
				Before=before;
			}

			///<summary>As this save leaves the case.</summary>
			public OrthoCaseState GetAfter(OrthoCase orthoCase) {
				return new OrthoCaseState(OrthoCaseTerms.Of(orthoCase,OrthoCaseSave),Before.IsActive && !OrthoCaseSave.IsClosed,OrthoCaseSave.PayPlanNum!=0 ? OrthoCaseSave.PayPlanNum : Before.PayPlanNum);
			}
		}

		private readonly OrthoCase _orthoCaseOpened;
		///<summary>As the window read the case, or as its own finished save left it.</summary>
		private OrthoCaseState _known;
		///<summary>What the window had then.</summary>
		private OrthoCaseTerms _shown;
		private Unanswered? _unanswered;

		///<param name="opened">As the window read it.</param>
		///<param name="shown">What the window would have saved then, before anybody typed.</param>
		public OrthoCaseSaver(OrthoCaseEditData opened,OrthoCaseTerms shown) {
			_orthoCaseOpened=opened.OrthoCase;
			_known=OrthoCaseState.Of(opened);
			_shown=shown;
			RowETag=opened.RowETag;
		}

		///<summary>For If-Match with the delete.</summary>
		public string RowETag { get; private set; }

		///<summary>Saves the case, after reading it once more: OrthoCaseTerms.Merge. A save before this one that got no answer goes first, word for word and with its key: this window's own work is not taken for
		///somebody else's. But not when somebody else changed the case since: it may never have been done, and would then put their amounts back. Throws ApiException, with nothing sent when somebody else changed
		///the same.</summary>
		public void Save(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) {
			OrthoCaseTerms typed=OrthoCaseTerms.Of(orthoCase,orthoCaseSave);
			string commands=orthoCaseSave.IsClosed+"|"+orthoCaseSave.PayPlanNum+"|"+string.Join(",",orthoCaseSave.DetachedProcNums);//what is done, beside the terms
			OrthoCaseEditData? stored=OrthoCaseReads.Get(orthoCase.OrthoCaseNum);
			if(_unanswered!=null && !IsKept()) {
				_unanswered=null;
			}
			if(_unanswered!=null && stored!=null && IsAsLeft(_unanswered,OrthoCaseState.Of(stored))) {
				if(Finish(_unanswered,typed.IsSame(_unanswered.Typed) && commands==_unanswered.Commands,out OrthoCaseState? left)) {
					return;
				}
				stored=OrthoCaseReads.Get(orthoCase.OrthoCaseNum);
				if(stored!=null && left?.IsSame(OrthoCaseState.Of(stored))==true) {
					RowETag=stored.RowETag;
				}
			}
			if(stored!=null) {//else it was deleted, which the API says
				(OrthoCaseTerms typed,OrthoCaseTerms sent)? unanswered=null;
				if(_unanswered!=null) {
					unanswered=(_unanswered.Typed,OrthoCaseTerms.Of(_unanswered.OrthoCase,_unanswered.OrthoCaseSave));
				}
				OrthoCaseTerms.Merge(orthoCase,orthoCaseSave,_shown,_known,OrthoCaseState.Of(stored),unanswered);
				orthoCaseSave.DetachedProcNums.RemoveAll(x => !stored.Procedures.Any(y => y.Link.ProcNum==x));//detached by the save before
			}
			_unanswered=new Unanswered(orthoCase.Copy(),orthoCaseSave,stored?.RowETag??RowETag,typed,commands,stored==null ? _known : OrthoCaseState.Of(stored));
			Send(orthoCase,_unanswered);
		}

		///<summary>Whether the last request got no answer, and is kept with its key.</summary>
		private bool IsKept() {
			return SetupLists.SetupListCalls.GetSession().KeptSaves.IsUnanswered(this);
		}

		///<summary>Nobody else changed anything: the case is as it was before that save, or as that save leaves it.</summary>
		private static bool IsAsLeft(Unanswered unanswered,OrthoCaseState stored) {
			return stored.IsSame(unanswered.Before) || stored.IsSame(unanswered.GetAfter(unanswered.OrthoCase));
		}

		///<summary>Sends it once more. True when the window has nothing beyond that save (isAlone). Else, when it is stored now, what the window knows of the case is what it left: whatever differs from that is
		///somebody else's. left: the case after it; null when it is not stored.</summary>
		private bool Finish(Unanswered unanswered,bool isAlone,out OrthoCaseState? left) {
			left=null;
			OrthoCase orthoCase=unanswered.OrthoCase.Copy();
			try {
				Send(orthoCase,unanswered);
			}
			catch(ApiPreconditionFailedException) {//it was not stored, and the case is another by now
				return false;
			}
			catch(ApiException ex) when(!isAlone && _unanswered==null && ex.Code!="idempotency_mismatch") {//not stored either: refused for what may have been corrected since
				ApiLog.Write("Edit Ortho Case: the save that got no answer was not stored: "+ex.ToLogLine());
				return false;
			}
			if(isAlone) {
				return true;
			}
			if(unanswered.OrthoCaseSave.IsClosed) {
				throw ApiPreconditionFailedException.WithMessage(ApiOperations.SaveOrthoCase.OperationId,"closed_before","",
					Lans.g("FormOrthoCase","This ortho case was closed by your last try, whose answer did not arrive. What you changed after that was not saved."));
			}
			left=unanswered.GetAfter(orthoCase);//with what the API answered, such as the banding date of its appointment
			_known=new OrthoCaseState(OrthoCaseTerms.GetKnown(unanswered.Typed,OrthoCaseTerms.Of(unanswered.OrthoCase,unanswered.OrthoCaseSave),left.Terms),left.IsActive,left.PayPlanNum);
			_shown=unanswered.Typed;
			return false;
		}

		private void Send(OrthoCase orthoCase,Unanswered unanswered) {
			try {
				OrthoCasesApi.Save(orthoCase,_orthoCaseOpened,unanswered.OrthoCaseSave,unanswered.RowETag,saved:this);
				_unanswered=null;
			}
			catch(ApiException ex) when(!ex.IsMaybeDone && !IsKept()) {//kept: the first try may still be done, and this one was not even looked at
				_unanswered=null;
				throw;
			}
		}
	}
}
