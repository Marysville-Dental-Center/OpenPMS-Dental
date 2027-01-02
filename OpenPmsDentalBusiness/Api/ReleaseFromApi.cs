// RD-9 (docs/port-notes/READS-RD9.md, section 8): the published release for a program without a database: the rows of forkreleasepart as the OpenPMS API gives them (ApiReleaseSource, the
// updater's own download, with this computer's certificate alone). ForkReleaseParts asks here, so all that reads the release works the same way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	public static class ReleaseFromApi {
		///<summary>So long the rows come from one answer, so that a manifest, its signature and its archive belong together.</summary>
		private static readonly TimeSpan _timeSpanKept=TimeSpan.FromMinutes(1);
		private static readonly object _lock=new object();
		private static ApiReleaseSource? _apiReleaseSource;
		private static long _timestampOpened;

		///<summary>Tests only.</summary>
		public static Func<ApiReleaseSource?>? FuncOpenOverride;

		public static bool IsOn {
			get { return StartWithoutDatabase.IsOn; }
		}

		///<summary>The next question asks the service anew.</summary>
		public static void Forget() {
			lock(_lock) {
				_apiReleaseSource?.Dispose();
				_apiReleaseSource=null;
			}
		}

		///<summary>Asks the service unless its answer is still kept, for a window that shows the release right after. Not on the UI thread: it waits. Throws IOException as GetRow.</summary>
		public static void Load() {
			lock(_lock) {
				Open();
			}
		}

		///<summary>Null when there is no such row. Throws IOException when the service does not say which release is published.</summary>
		public static ForkReleasePart? GetRow(ForkReleasePartType forkReleasePartType) {
			lock(_lock) {
				string? rawBase64=Open().GetPartBase64((ForkReleasePartTypeNumber)(int)forkReleasePartType);
				return rawBase64==null ? null : new ForkReleasePart { PartType=forkReleasePartType,RawBase64=rawBase64 };
			}
		}

		///<summary>The archive in its parts. Throws IOException when the download broke off, or another release was published meanwhile.</summary>
		public static List<ForkReleasePart> GetSegments(ForkReleasePartType forkReleasePartType) {
			lock(_lock) {
				try {
					return Open().GetSegmentsBase64((ForkReleasePartTypeNumber)(int)forkReleasePartType).Select(x => new ForkReleasePart { PartType=forkReleasePartType,RawBase64=x }).ToList();
				}
				catch(Exception ex) when(ex is ReleaseReplacedException || ex is ReleaseBusyException) {
					Forget();
					throw new IOException(ex is ReleaseReplacedException ? ex.Message : "The server is busy. Try again in a few minutes.",ex);
				}
			}
		}

		///<summary>Under _lock.</summary>
		private static ApiReleaseSource Open() {
			if(_apiReleaseSource!=null && TimeProvider.System.GetElapsedTime(_timestampOpened)<_timeSpanKept) {
				return _apiReleaseSource;
			}
			Forget();
			try {
				_apiReleaseSource=(FuncOpenOverride??OpenOfThisComputer)();
			}
			catch(ReleaseBusyException ex) {
				throw new IOException("The server is not ready with the published release. Try again in a few minutes.",ex);
			}
			catch(InvalidDataException ex) {//no IOException, which is what everybody catches here
				throw new IOException("The OpenPMS API's answer about the published release could not be read.",ex);
			}
			_timestampOpened=TimeProvider.System.GetTimestamp();
			return _apiReleaseSource??throw new IOException("The OpenPMS API did not say which release is published.");
		}

		private static ApiReleaseSource? OpenOfThisComputer() {
			return ApiReleaseSource.FromProgramFolder(System.Windows.Forms.Application.StartupPath,x => ApiLog.Write("RD-9: "+x));
		}
	}
}
