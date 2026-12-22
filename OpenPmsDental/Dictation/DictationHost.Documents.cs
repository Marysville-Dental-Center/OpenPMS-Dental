// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/port-notes/SCRIBE-7.md): what the documents drafted from the chart need of the
// sign-in: whether they are there (dictation is on, the user may dictate, and the practice has drafts on, as read since the sign-in), the OpenPMS API's
// session, and the closing of their jobs. A job to close is noted in the outbox first, so one the API could not be told of is closed at the next chance,
// by the next start at the latest. A document's window closes without a question when the sign-in ends.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed partial class DictationHost {
		private readonly Dictionary<string,FrmDocumentDraft> _dictDocuments=new Dictionary<string,FrmDocumentDraft>(StringComparer.Ordinal);

		///<summary>Whether Write Narrative, Write Letter and Visit Summary are there. Once there they stay for the sign-in (U8).</summary>
		public bool AreDocumentsShown { get; private set; }

		///<summary>What a document is written with in this sign-in. Null when nobody is signed in to dictation.</summary>
		public DocumentDraftOptions? MakeDocumentOptions(DocumentKind documentKind,long patNum) {
			if(_speechClient==null || _outbox==null) {
				return null;
			}
			SpeechClient speechClient=_speechClient;
			DictationOutbox dictationOutbox=_outbox;
			return new DocumentDraftOptions(documentKind,speechClient,patNum) {
				HasAftercare=_speechSetup?.HasAftercare??false,
				ActionCloseJob=(jobNum,isUsed) => _parts.ActionBackground(() => CloseDocumentJob(speechClient,dictationOutbox,jobNum,isUsed)),
				ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,ActionLog=_parts.ActionLog,
			};
		}

		///<summary>In the background.</summary>
		private void CloseDocumentJob(SpeechClient speechClient,DictationOutbox dictationOutbox,long jobNum,bool isUsed) {
			try {
				if(isUsed) {
					dictationOutbox.QueueAccept(jobNum,DocumentDraftReader.KindDocument);
				}
				else {
					dictationOutbox.QueueDiscard(jobNum);
				}
				dictationOutbox.SendAccepts(speechClient);
				return;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_parts.ActionLog("Speech job "+jobNum.ToString(CultureInfo.InvariantCulture)+": its closing could not be noted here: "+ex.GetType().Name);
			}
			try {
				if(isUsed) {
					speechClient.AcceptJob(jobNum,DocumentDraftReader.KindDocument);
				}
				else {
					speechClient.DiscardJob(jobNum);
				}
			}
			catch(ApiException ex) {//it expires by itself after the practice's days
				_parts.ActionLog("Speech job "+jobNum.ToString(CultureInfo.InvariantCulture)+" could not be closed: "+ex.ToLogLine());
			}
		}

		///<summary>The open window of a document, null for none. key: what it is written about ("claim 12").</summary>
		public FrmDocumentDraft? FindDocument(string key) {
			return _dictDocuments.GetValueOrDefault(key);
		}

		///<summary>Keeps an open window until it closes.</summary>
		public void AddDocument(string key,FrmDocumentDraft frmDocumentDraft) {
			_dictDocuments[key]=frmDocumentDraft;
			frmDocumentDraft.Ended+=() => {
				if(ReferenceEquals(FindDocument(key),frmDocumentDraft)) {
					_dictDocuments.Remove(key);
				}
			};
		}

		private void CloseDocuments() {
			foreach(FrmDocumentDraft frmDocumentDraft in _dictDocuments.Values.ToList()) {
				frmDocumentDraft.CloseNow();
			}
			_dictDocuments.Clear();
		}
	}
}
