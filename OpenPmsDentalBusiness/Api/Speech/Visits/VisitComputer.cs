// SCRIBE-8 (docs/port-notes/SCRIBE-8.md, "Another copy of the program"): says to every copy of the program in this Windows session that a visit is being recorded
// here, so that a second one does not use the microphone for something else, or record a visit beside it. A named semaphore of Windows: it is there only while a
// program has it open, so it is free again however that program ended. It holds nothing, and says nothing about whose visit it is.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	public sealed class VisitComputer {
		///<summary>Local: of this Windows session, as the microphone and the windows are.</summary>
		private const string _nameInProgram=@"Local\OpenPMS-Dental-VisitRecording";
		private readonly string _name;

		///<summary>name: another one for a test.</summary>
		public VisitComputer(string name=_nameInProgram) {
			_name=name;
		}

		///<summary>From here on a visit is recorded on this computer, until it is disposed, on any thread. Null while another one is.</summary>
		public IDisposable? TryTake() {
			Semaphore? semaphore=null;
			try {
				semaphore=new Semaphore(1,1,_name);
				if(semaphore.WaitOne(0)) {
					return new Taken(semaphore);
				}
			}
			catch(Exception ex) when(ex is UnauthorizedAccessException || ex is WaitHandleCannotBeOpenedException || ex is IOException) {
				//It is there and cannot be opened: a copy of the program that runs as administrator has it.
			}
			semaphore?.Dispose();
			return null;
		}

		///<summary>Whether a visit is recorded on this computer, by this copy of the program or another. Waits for nothing.</summary>
		public bool IsTaken() {
			try {
				if(!Semaphore.TryOpenExisting(_name,out Semaphore? semaphore)) {
					return false;
				}
				using(semaphore) {
					if(!semaphore.WaitOne(0)) {
						return true;
					}
					semaphore.Release();
					return false;
				}
			}
			catch(Exception ex) when(ex is UnauthorizedAccessException || ex is IOException) {
				return true;
			}
		}

		private sealed class Taken:IDisposable {
			private Semaphore? _semaphore;

			public Taken(Semaphore semaphore) {
				_semaphore=semaphore;
			}

			public void Dispose() {
				Semaphore? semaphore=Interlocked.Exchange(ref _semaphore,null);
				semaphore?.Release();
				semaphore?.Dispose();
			}
		}
	}
}
