// PARITY-WEB (docs/specs/parity-web.md, section 12): the messages of the Confirmation List, made before the first one goes out, so that staff see each and can change the text for this once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>A chosen line of the list.</summary>
	public sealed class ConfirmMessageRow {
		public int Index { get; set; }
		public long PatNum { get; set; }
		public long Guarantor { get; set; }
		public string Name { get; set; }="";
		///<summary>The guarantor's when families are grouped.</summary>
		public string Address { get; set; }="";
		///<summary>With the names and the clinic, for the fields of the text.</summary>
		public Patient Patient { get; set; }=new Patient();
		public Appointment Appointment { get; set; }=new Appointment();
	}

	///<summary>One message: of one line, or of a family's lines.</summary>
	public sealed class ConfirmMessage {
		public ConfirmMessage(List<ConfirmMessageRow> listRows,string text) {
			ListRows=listRows;
			Text=text;
		}

		public List<ConfirmMessageRow> ListRows { get; }
		public string Text { get; }
		///<summary>Of the last line, whose address the message goes to.</summary>
		public int Index => ListRows[ListRows.Count-1].Index;
		public Patient Patient => ListRows[ListRows.Count-1].Patient;
		public List<long> ListAptNums => ListRows.ConvertAll(x => x.Appointment.AptNum);
	}

	public static class ConfirmMessages {
		///<summary>In the order of the list. isGrouped: lines of one family that follow each other become one message, by templateFamily with its [FamilyApptList]; a line alone goes by template.</summary>
		public static List<ConfirmMessage> Make(IReadOnlyList<ConfirmMessageRow> listRows,bool isGrouped,string template,string templateFamily) {
			List<ConfirmMessage> listMessages=new List<ConfirmMessage>();
			for(int i=0;i<listRows.Count;i++) {
				List<ConfirmMessageRow> listRowsMessage=new List<ConfirmMessageRow> { listRows[i] };
				while(isGrouped && i<listRows.Count-1 && listRows[i+1].Guarantor==listRows[i].Guarantor) {
					i++;
					listRowsMessage.Add(listRows[i]);
				}
				string text=listRowsMessage.Count==1 ? PatComm.BuildAppointmentMessage(listRows[i].Patient,listRows[i].Appointment,template)
					: templateFamily.Replace("[FamilyApptList]",string.Join("\r\n",listRowsMessage.Select(x => PatComm.BuildAppointmentMessage(x.Patient,x.Appointment))));
				listMessages.Add(new ConfirmMessage(listRowsMessage,text));
			}
			return listMessages;
		}
	}
}
