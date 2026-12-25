// Card numbers typed into notes that have nothing to do with a card (docs/specs/api-ledger.md, section 9, number 80; owner, 2026-12-24: "Yes, in all four (Recommended)"): commlogs, tasks,
// appointment notes and the family's financial note, and the notes on calls. Every place that saves a new or changed text asks here first, before the text is stored, sent to the OpenPMS API,
// kept on this computer or signed. Clinical notes, texts and e-mails stay as they were written.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness {
	///<summary>One method for each kind of note. Each gives the text back with every whole card number masked by the rule of payment notes (CardNote), and nothing else changed. A text that is the
	///stored one, its line ends aside, comes back as it is: funcGetOld reads the stored one, null for a new record or a copy. The member IDs and group numbers of the patient's own plans stay
	///whatever they look like. The OpenPMS API does the same.</summary>
	public static class TypedNotes {
		///<summary>Tests without a database only: the numbers of a patient's plans, or of the whole family's, in place of a read.</summary>
		public static Func<long,bool,List<string>>? FuncGetNumbersOverride { get; set; }
		///<summary>Tests without a database only: the patient a stored task is about.</summary>
		public static Func<long,long>? FuncGetPatNumOfTaskOverride { get; set; }

		public static string? OfCommlog(string? note,Func<string?>? funcGetOld,long patNum) {
			return Mask(note,funcGetOld,() => GetNumbers(patNum,isFamily:false));
		}

		///<summary>A task's description, long or short, a note on it, the text or the description of an attachment.</summary>
		public static string? OfTask(string? text,Func<string?>? funcGetOld,Task? task) {
			return Mask(text,funcGetOld,() => GetNumbers(GetPatNum(task),isFamily:false));
		}

		///<summary>The same, for a note or an attachment whose task is not at hand.</summary>
		public static string? OfTask(string? text,Func<string?>? funcGetOld,long taskNum) {
			return Mask(text,funcGetOld,() => GetNumbers(taskNum==0 ? 0 : FuncGetPatNumOfTaskOverride?.Invoke(taskNum)??GetPatNum(Tasks.GetOne(taskNum)),isFamily:false));
		}

		public static string? OfAppointment(string? note,Func<string?>? funcGetOld,long patNum) {
			return Mask(note,funcGetOld,() => GetNumbers(patNum,isFamily:false));
		}

		///<summary>The family's financial note and its urgent one. patNum: any member's.</summary>
		public static string? OfFamily(string? note,Func<string?>? funcGetOld,long patNum) {
			return Mask(note,funcGetOld,() => GetNumbers(patNum,isFamily:true));
		}

		///<summary>A note on a call, a text or a contact. patNum: the patient the contact is linked to, 0 for none.</summary>
		public static string? OfCall(string? note,Func<string?>? funcGetOld,long patNum) {
			return Mask(note,funcGetOld,() => GetNumbers(patNum,isFamily:false));
		}

		private static string? Mask(string? text,Func<string?>? funcGetOld,Func<List<string>> funcGetNumbers) {
			if(string.IsNullOrEmpty(text)) {
				return text;
			}
			string masked=CardNote.WithoutCardNumbers(text,null);
			if(masked==text) {//nearly every note: nothing is read for it
				return text;
			}
			if(funcGetOld!=null && IsSameText(text,funcGetOld())) {
				return text;
			}
			List<string> listNumbers=funcGetNumbers();
			return listNumbers.Count==0 ? masked : CardNote.WithoutCardNumbers(text,null,listNumbers.ToArray());
		}

		///<summary>A text box gives back other line ends than it was given.</summary>
		private static bool IsSameText(string text1,string? text2) {
			return text1.Replace("\r\n","\n")==(text2??"").Replace("\r\n","\n");
		}

		///<summary>The digits alone: an ID may have letters, and a person may type it without them. Also the digits of each stretch between letters, dashes and spaces aside, and
		///each run of digits: typed with its letters, one that is long enough could pass as a card's number. The OpenPMS API reads an ID the same way.</summary>
		private static List<string> GetNumbers(long patNum,bool isFamily) {
			if(patNum==0) {
				return new List<string>();
			}
			return (FuncGetNumbersOverride??InsSubs.GetNumbersOfPlans)(patNum,isFamily)
				.SelectMany(x => Regex.Split(x,"[^0-9]+").Concat(Regex.Split(x,@"\p{L}+")).Append(x)).Select(x => new string(x.Where(char.IsAsciiDigit).ToArray())).Where(x => x!="").Distinct().ToList();
		}

		private static long GetPatNum(Task? task) {
			if(task==null || task.KeyNum==0) {
				return 0;
			}
			if(task.ObjectType==TaskObjectType.Patient) {
				return task.KeyNum;
			}
			return task.ObjectType==TaskObjectType.Appointment ? Appointments.GetOneApt(task.KeyNum)?.PatNum??0 : 0;
		}
	}
}
