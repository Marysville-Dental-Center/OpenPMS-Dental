// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-2b.md): the lines of a dictated exam's findings, put at the end of the visit's group
// note by the rules a note typed in its row is saved with (ProcNoteEditing.Save): read again first, the permissions asked again, another user's newer text kept. A note with
// a signature is left alone, since adding to it would clear the signature. What is written is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed class DictationVisitNoteWriter {
		public const string TextNone="The findings were not added to a note: there is no group note of today that can be typed in, or more than one. Copy them into the note you write:";
		public const string TextSigned="The visit's group note is signed, so the findings were not added to it. Copy them where they belong:";
		public const string TextNotSaved="The findings could not be added to the visit's group note. Copy them where they belong:";
		private readonly IDictationRecords _dictationRecords;

		public DictationVisitNoteWriter(IDictationRecords dictationRecords) {
			_dictationRecords=dictationRecords;
		}

		///<summary>"" when the lines are in the note, else why not, in staff words. funcPrepare: saves what is typed in the note's row of Progress Notes first
		///(ControlChart.PrepareNoteWindow); "" when the note may be written.</summary>
		public string Append(long patNum,IReadOnlyList<string> listLines,Func<long,string> funcPrepare) {
			try {
				DictationTarget? dictationTarget=_dictationRecords.GetVisitNote(patNum);
				if(dictationTarget==null) {
					return TextNone;
				}
				if(funcPrepare(dictationTarget.ProcNum)!="") {
					return TextNotSaved;
				}
				for(int i=0;i<2;i++) {//once more when another user saved the note in between
					ProcNote? procNoteAtLoad=ProcNotes.GetNewestForProc(dictationTarget.ProcNum);
					Procedure? procedure=ProcNoteEditing.LoadProcedure(dictationTarget.ProcNum);
					if(procedure==null || procedure.PatNum!=patNum) {
						return TextNone;
					}
					if(!string.IsNullOrEmpty(procedure.Signature) || !string.IsNullOrEmpty(procedure.Signature2)) {
						return TextSigned;
					}
					string note=ProcNoteEditing.NormalizeLineBreaks(procedure.Note);
					string text=string.Join("\r\n",listLines);
					ProcNoteSaveResult result=ProcNoteEditing.Save(dictationTarget.ProcNum,procNoteAtLoad,note.TrimEnd()+(note.Trim()=="" ? "" : "\r\n")+text,
						Security.CurUser.UserNum,isAuditMode:false);
					if(result.Status==ProcNoteSaveStatus.Saved) {
						return "";
					}
					if(result.Status!=ProcNoteSaveStatus.MergeNeeded) {
						return TextNotSaved;
					}
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Dictation: findings were not added to the visit's note: "+ex.GetType().Name);//a database message can quote the note
			}
			return TextNotSaved;
		}
	}
}
