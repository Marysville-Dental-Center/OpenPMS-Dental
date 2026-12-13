// The program's release channel (docs/specs/fork-rows.md, package FORK-ROWS, section 4.3): the rows of forkreleasepart, the published release's
// program part and runtime part, each a manifest and the segments of its archive. Replaces the release methods of DocumentMiscs, which kept the
// same rows in Open Dental's documentmisc table (DocumentMiscType 100 to 103); ForkReleases reads and writes the release only through this class.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>The published release's rows (forkreleasepart). A part is the program part (ProgramManifest and ProgramSegment rows) or the runtime
	///part (RuntimeManifest and RuntimeSegment rows). Middle Tier aware as DocumentMiscs is: a Middle Tier client sends each call to the server (the
	///program publishes over a direct connection only, ForkReleases.Publish). Every value goes in as a parameter.</summary>
	public class ForkReleaseParts {
		///<summary>The manifest's file name of the program part, as it was in documentmisc.</summary>
		public const string FILE_NAME_PROGRAM_MANIFEST="ForkRelease.manifest";
		///<summary>The manifest's file name of the runtime part, as it was in documentmisc.</summary>
		public const string FILE_NAME_RUNTIME_MANIFEST="ForkRuntime.manifest";

		///<summary>True for the runtime part (RuntimeManifest and RuntimeSegment rows), false for the program part.</summary>
		public static bool IsRuntime(ForkReleasePartType forkReleasePartType) {
			Meth.NoCheckMiddleTierRole();
			return forkReleasePartType==ForkReleasePartType.RuntimeManifest || forkReleasePartType==ForkReleasePartType.RuntimeSegment;
		}

		///<summary>The manifest row type of the part (isRuntime: the runtime part).</summary>
		public static ForkReleasePartType GetManifestType(bool isRuntime) {
			Meth.NoCheckMiddleTierRole();
			return isRuntime ? ForkReleasePartType.RuntimeManifest : ForkReleasePartType.ProgramManifest;
		}

		///<summary>The segment row type of the part (isRuntime: the runtime part).</summary>
		public static ForkReleasePartType GetSegmentType(bool isRuntime) {
			Meth.NoCheckMiddleTierRole();
			return isRuntime ? ForkReleasePartType.RuntimeSegment : ForkReleasePartType.ProgramSegment;
		}

		///<summary>The documentmisc type the same rows had (and, until FORK-ROWS-2, still get for releases before FORK-ROWS): ProgramManifest 100,
		///ProgramSegment 101, RuntimeManifest 102, RuntimeSegment 103. Step 2026121242 maps them the other way.</summary>
		public static DocumentMiscType GetDocumentMiscType(ForkReleasePartType forkReleasePartType) {
			Meth.NoCheckMiddleTierRole();
			switch(forkReleasePartType) {
				case ForkReleasePartType.ProgramManifest:
					return DocumentMiscType.ForkReleaseManifest;
				case ForkReleasePartType.ProgramSegment:
					return DocumentMiscType.ForkReleaseSegment;
				case ForkReleasePartType.RuntimeManifest:
					return DocumentMiscType.ForkRuntimeManifest;
				case ForkReleasePartType.RuntimeSegment:
					return DocumentMiscType.ForkRuntimeSegment;
				default:
					throw new ArgumentOutOfRangeException(nameof(forkReleasePartType),"Not a release part type: "+(int)forkReleasePartType+".");
			}
		}

		///<summary>The manifest row of the part (isRuntime: the runtime part), or null when none is published.</summary>
		public static ForkReleasePart? GetManifest(bool isRuntime) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ForkReleasePart?>(MethodBase.GetCurrentMethod(),isRuntime);
			}
			string command="SELECT * FROM forkreleasepart WHERE PartType="+POut.Int((int)GetManifestType(isRuntime))+" ORDER BY ForkReleasePartNum DESC LIMIT 1";
			return Crud.ForkReleasePartCrud.SelectOne(command);
		}

		///<summary>Every segment of the part's archive (isRuntime: the runtime part), with its data, ordered by segment number.</summary>
		public static List<ForkReleasePart> GetSegments(bool isRuntime) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ForkReleasePart>>(MethodBase.GetCurrentMethod(),isRuntime);
			}
			string command="SELECT * FROM forkreleasepart WHERE PartType="+POut.Int((int)GetSegmentType(isRuntime))+" ORDER BY FileName,ForkReleasePartNum";
			return Crud.ForkReleasePartCrud.SelectMany(command);
		}

		///<summary>Replaces the part (isRuntime: the runtime part): deletes its manifest and segments, inserts the new segments (file names 0001 and
		///up), then the manifest last, so a reader that finds a manifest finds its segments too (the manifest's archive hash catches a half-written
		///part). The other part's rows are not touched.</summary>
		public static void Replace(bool isRuntime,string manifestBase64,List<string> listSegmentsBase64) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),isRuntime,manifestBase64,listSegmentsBase64);
				return;
			}
			string command="DELETE FROM forkreleasepart WHERE PartType IN ("+POut.Int((int)GetManifestType(isRuntime))+","
				+POut.Int((int)GetSegmentType(isRuntime))+")";
			Db.NonQ(command);
			for(int i=0;i<listSegmentsBase64.Count;i++) {
				ForkReleasePart forkReleasePartSegment=new ForkReleasePart();
				forkReleasePartSegment.PartType=GetSegmentType(isRuntime);
				forkReleasePartSegment.FileName=(i+1).ToString("0000",System.Globalization.CultureInfo.InvariantCulture);
				forkReleasePartSegment.DateCreated=DateTime.Today;
				forkReleasePartSegment.RawBase64=listSegmentsBase64[i];
				Crud.ForkReleasePartCrud.Insert(forkReleasePartSegment);
			}
			ForkReleasePart forkReleasePartManifest=new ForkReleasePart();
			forkReleasePartManifest.PartType=GetManifestType(isRuntime);
			forkReleasePartManifest.FileName=isRuntime ? FILE_NAME_RUNTIME_MANIFEST : FILE_NAME_PROGRAM_MANIFEST;
			forkReleasePartManifest.DateCreated=DateTime.Today;
			forkReleasePartManifest.RawBase64=manifestBase64;
			Crud.ForkReleasePartCrud.Insert(forkReleasePartManifest);
		}

		///<summary>Number of rows of the type, without reading their data.</summary>
		public static long CountForType(ForkReleasePartType forkReleasePartType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),forkReleasePartType);
			}
			string command="SELECT COUNT(*) FROM forkreleasepart WHERE PartType="+POut.Int((int)forkReleasePartType);
			return PIn.Long(Db.GetScalar(command));
		}
	}
}
