// READS-FILES (docs/specs/api-practice-files.md): what the program asks about the server's file store when it starts and in Data Paths.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public enum PracticeStoreState {
		///<summary>This computer opens the files itself, so it has to reach their folder: the area isn't read through the API, or the server takes no files.</summary>
		NotServed,
		///<summary>The server serves the files, and hasn't looked after its store yet (just after its start), or didn't answer. Never read as Away.</summary>
		Unknown,
		///<summary>The server serves the files and doesn't reach its store.</summary>
		Away,
		Answers,
	}

	public static class PracticeStore {
		///<summary>Asks the server. Throws nothing.</summary>
		public static PracticeStoreState GetState() {
			if(!PracticeFiles.IsOn()) {
				return PracticeStoreState.NotServed;
			}
			PracticeStoreState practiceStoreState=PracticeStoreState.NotServed;
			PracticeFiles.Wait(() => {
				try {
					DocumentStore documentStore=SetupListCalls.GetSession().Send<DocumentStore>(new ApiCall(ApiOperations.GetDocumentStore)).Value!;
					practiceStoreState=documentStore.AcceptsFiles!=true ? PracticeStoreState.NotServed
						: documentStore.IsAvailable==null ? PracticeStoreState.Unknown
						: documentStore.IsAvailable.Value ? PracticeStoreState.Answers : PracticeStoreState.Away;
				}
				catch(ApiForbiddenException ex) {//an older version answers only a user with the Imaging module
					ApiLog.Write("READS-FILES: the state of the file store is not told to this user: "+ex.ToLogLine());
				}
				catch(ApiException ex) {
					ApiLog.Write("READS-FILES: the state of the file store is not known: "+ex.ToLogLine());
					practiceStoreState=PracticeStoreState.Unknown;
				}
			});
			return practiceStoreState;
		}

		///<summary>What to tell at the start of the program; blank when there is nothing to tell. The program goes on: another path on this computer would not help.</summary>
		public static string GetMessageAtStart(PracticeStoreState practiceStoreState) {
			return practiceStoreState!=PracticeStoreState.Away ? "" : Lans.g("PracticeFiles","The server can't reach the place where images and other files are kept. They can't be opened or saved until it "
				+"can. Please tell the person who looks after the server.");
		}

		///<summary>After the path of the letter templates was saved: whether the server serves that folder. Asks again even when it said no a moment ago. True also when it isn't known. Throws nothing.</summary>
		public static bool AreLetterTemplatesServed() {
			if(!PracticeFiles.IsOn()) {
				return true;
			}
			try {
				PracticeFiles.ForgetNotServed(PracticeFolder.LetterTemplates);
				return PracticeFiles.GetNames(PracticeFolder.LetterTemplates)!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-FILES: whether the letter templates are served is not known: "+ex.ToLogLine());
				return true;
			}
		}
	}
}
