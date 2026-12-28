// What the ERA payment window can't take from the ERA because nobody can read it: the amounts of its rows, whose cells are blank, and the sentences of the strip above them (docs/port-notes/B-ERA.md,
// "A paid amount that can't be read"). One way for both sources: the program's own reading (Etranss.TryImportEraClaimData) and the OpenPMS API's (previewEraClaim).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public sealed class EraRowsNotRead {
		private readonly Dictionary<ClaimProc,List<string>> _dictAmounts=new Dictionary<ClaimProc,List<string>>();
		private readonly List<string> _listTexts=new List<string>();

		///<summary>The names of the members of claimProc that have no amount of the ERA, such as InsPayAmt.</summary>
		public void SetAmounts(ClaimProc claimProc,IEnumerable<string>? listNames) {
			List<string> listNamesNew=listNames?.ToList()??new List<string>();
			if(listNamesNew.Count>0) {
				_dictAmounts[claimProc]=listNamesNew;
			}
		}

		///<summary>The names for a row in which the amounts of these lines are added up.</summary>
		public static List<string> GetNames(ClaimProc claimProc,List<Hx835_Proc> listHx835_Procs) {
			bool isPreauth=claimProc.Status==ClaimProcStatus.Preauth;
			List<string> listNames=new List<string>();
			void AddIfNotKnown(EnumEraAmount enumEraAmount,string name) {
				if(listHx835_Procs.Any(x => !EraShown.IsKnown(x,enumEraAmount))) {
					listNames.Add(name);
				}
			}
			AddIfNotKnown(EnumEraAmount.Deductible,nameof(ClaimProc.DedApplied));
			AddIfNotKnown(EnumEraAmount.Allowed,nameof(ClaimProc.AllowedOverride));
			AddIfNotKnown(isPreauth ? EnumEraAmount.PreAuthInsEst : EnumEraAmount.InsPaid,isPreauth ? nameof(ClaimProc.InsPayEst) : nameof(ClaimProc.InsPayAmt));
			AddIfNotKnown(EnumEraAmount.Writeoff,nameof(ClaimProc.WriteOff));
			return listNames;
		}

		///<summary>An amount of a row as its cell shows it: blank for one that can't be read in the ERA, until something is entered.</summary>
		public string GetAmountText(ClaimProc claimProc,string name,double value) {
			return value==0 && _dictAmounts.TryGetValue(claimProc,out List<string>? listNames) && listNames.Contains(name) ? "" : value.ToStringNetFx("F");
		}

		///<summary>What of the payment itself and of the claim, with its other parts, can't be read: sentences for staff, each once.</summary>
		public void SetTexts(IEnumerable<string> listTexts) {
			_listTexts.Clear();
			_listTexts.AddRange(listTexts.Distinct());
		}

		public void SetTexts(X835 x835,List<Hx835_Claim> listLoops) {
			SetTexts(x835.ListNotRead.Concat(listLoops.SelectMany(x => x.ListNotRead)).Where(x => x.Leaves!=EnumEraNotReadLeaves.Nothing).Select(x => x.GetWords()));
		}

		///<summary>For the strip; empty when there is nothing to say.</summary>
		public string GetTexts() {
			return EraNotRead.GetFirst(_listTexts);
		}
	}
}
