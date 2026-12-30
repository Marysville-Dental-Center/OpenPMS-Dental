// READS-FORMS (docs/port-notes/READS-FORMS.md, section 9): the people of the family and the insurance that an eForm offers to choose from, in one answer of the OpenPMS API (getInsPlansToChoose with ForForm).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbInsPending=OpenPmsDentalBusiness.InsPending;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>First and last names only, since the patient may be filling at a kiosk.</summary>
	public sealed class EFormFamily {
		private readonly InsPlansToChoose _insPlansToChoose;

		public static bool IsOn => InsPlanChoices.IsOn();

		private EFormFamily(InsPlansToChoose insPlansToChoose) {
			_insPlansToChoose=insPlansToChoose;
		}

		///<summary>Waits for the answer; throws ApiException.</summary>
		public static EFormFamily Read(long patNum) {
			InsPlansToChoose insPlansToChoose=SetupListCalls.Send<InsPlansToChoose>(new ApiCall(ApiOperations.GetInsPlansToChoose) { PathValues=SetupListCalls.Path("PatNum",patNum),
				Query=new[] { new KeyValuePair<string,string>("ForForm","true") } }).Value!;
			if(insPlansToChoose.Family==null || insPlansToChoose.InsPendings==null) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetInsPlansToChoose.OperationId,"Family");
			}
			return new EFormFamily(insPlansToChoose);
		}

		///<summary>Without deleted ones, the guarantor first: of each the number and the names.</summary>
		public List<DbPatient> GetMembers() {
			return _insPlansToChoose.Family!.Select(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName }).ToList();
		}

		///<summary>"" for somebody who is not of the family.</summary>
		public string GetNameFirstLast(long patNum) {
			return GetNameFirstLast(_insPlansToChoose.Family!.Find(x => x.PatNum==patNum));
		}

		private static string GetNameFirstLast(PatientNames? patientNames) {
			return patientNames==null ? "" : (patientNames.FName+" "+patientNames.LName).Trim();
		}

		///<summary>As EFormInsPick.GetExistingSummary; "" also for an insurance that is nobody's of the family.</summary>
		public string GetSummary(string valueString) {
			long insSubNum=EFormInsPick.GetInsSubNum(valueString);
			if(insSubNum>0) {
				InsPlanToChoose? insPlanToChoose=_insPlansToChoose.InsSubs.Find(x => x.InsSubNum==insSubNum);
				return insPlanToChoose==null ? "" : EFormInsPick.GetSummary(insPlanToChoose.CarrierName,GetNameFirstLast(insPlanToChoose.SubscriberName),isPending:false);
			}
			long insPendingNum=EFormInsPick.GetInsPendingNum(valueString);
			InsPendingToChoose? insPendingToChoose=insPendingNum==0 ? null : _insPlansToChoose.InsPendings!.Find(x => x.InsPendingNum==insPendingNum);
			return insPendingToChoose==null ? "" : EFormInsPick.GetSummary(insPendingToChoose.CarrierName,GetNameFirstLast(insPendingToChoose.SubscriberName),isPending:true);
		}

		///<summary>As EFormInsPick.GetExistingChoices: no plan that is gone or hidden, and the same pending insurance once.</summary>
		public List<EFormInsPickChoice> GetExistingChoices() {
			List<EFormInsPickChoice> listChoices=_insPlansToChoose.InsSubs.Where(x => !x.IsPlanGone && !x.IsPlanHidden).Select(x => new EFormInsPickChoice { Value=EFormInsPick.ToValueInsSub(x.InsSubNum),
				Display=EFormInsPick.GetChoiceDisplay(x.CarrierName,GetNameFirstLast(x.SubscriberName),x.SubscriberID??"",isPending:false) }).ToList();
			List<DbInsPending> listInsPendingsShown=new List<DbInsPending>();
			foreach(InsPendingToChoose insPendingToChoose in _insPlansToChoose.InsPendings!) {
				DbInsPending insPending=new DbInsPending { PatNumSubscriber=insPendingToChoose.PatNumSubscriber,SubscriberID=insPendingToChoose.SubscriberID,CarrierName=insPendingToChoose.CarrierName };
				if(listInsPendingsShown.Exists(x => InsPendings.IsSameInsurance(x,insPending))) {
					continue;
				}
				listInsPendingsShown.Add(insPending);
				listChoices.Add(new EFormInsPickChoice { Value=EFormInsPick.ToValueInsPending(insPendingToChoose.InsPendingNum),IsPending=true,
					Display=EFormInsPick.GetChoiceDisplay(insPending.CarrierName,GetNameFirstLast(insPendingToChoose.SubscriberName),insPending.SubscriberID,isPending:true) });
			}
			return listChoices;
		}
	}
}
