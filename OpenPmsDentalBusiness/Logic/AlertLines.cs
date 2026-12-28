// READS-TASKS, piece B6 (docs/port-notes/READS-TASKS.md, section 5): the program's alerts of a user as the Alerts menu and its window list them. Alerts that say the same are one line; marking or deleting it
// takes them all.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness {
	///<summary>Items: one for each line, with the numbers of all alerts that say the same in TagOD (List of long). Reads: one for each line that the user has read, which is only when all of its alerts are
	///read. NumsRead: every alert that the user has read. Immutable.</summary>
	public sealed class AlertLines {
		public static AlertLines None { get; }=new AlertLines(new List<AlertItem>(),new List<AlertRead>(),new HashSet<long>());
		public IReadOnlyList<AlertItem> Items { get; }
		public IReadOnlyList<AlertRead> Reads { get; }
		public IReadOnlyCollection<long> NumsRead { get; }

		private AlertLines(List<AlertItem> listAlertItems,List<AlertRead> listAlertReads,HashSet<long> hashSetNumsRead) {
			Items=listAlertItems;
			Reads=listAlertReads;
			NumsRead=hashSetNumsRead;
		}

		///<summary>listAlertItemsForUser: all that the user sees, in the order they were raised.</summary>
		public static AlertLines Make(IReadOnlyList<AlertItem> listAlertItemsForUser,IEnumerable<long> enumerableNumsRead,long userNum) {
			List<AlertItem> listLines=new List<AlertItem>();
			foreach(AlertItem alertItem in listAlertItemsForUser.Where(x => x.Type!=AlertType.ClinicsChangedInternal)) {//That one is not for people.
				AlertItem? alertItemLine=listLines.Find(x => AlertItems.AreDuplicates(alertItem,x));
				if(alertItemLine==null) {
					alertItem.TagOD=new List<long> { alertItem.AlertItemNum };
					listLines.Add(alertItem);
				}
				else {
					((List<long>)alertItemLine.TagOD).Add(alertItem.AlertItemNum);
				}
			}
			HashSet<long> hashSetNumsRead=enumerableNumsRead.ToHashSet();
			List<AlertRead> listAlertReads=AlertList.GetReadsOfShown(listLines,hashSetNumsRead.Select(x => new AlertRead(x,userNum)).ToList());
			return new AlertLines(listLines,listAlertReads,hashSetNumsRead);
		}

		///<summary>The alerts of the line that are not read yet.</summary>
		public List<long> GetNumsUnread(AlertItem alertItem) => AlertList.GetAlertItemNums(alertItem).Where(x => !NumsRead.Contains(x)).ToList();
	}
}
