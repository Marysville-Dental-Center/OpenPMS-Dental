// The program's release channel (docs/specs/fork-rows.md, package FORK-ROWS, section 4): one row of the published release, a manifest or a
// segment of the program part or the runtime part. A fork table; Open Dental has no such table.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness {
	///<summary>One row of the published release (forkreleasepart; unique on PartType and FileName): the manifest of a part (FileName
	///ForkRelease.manifest or ForkRuntime.manifest) or one segment of its archive (FileName the four-digit segment number from 0001), its data as
	///base64. Written only by ForkReleaseParts.Replace, read by ForkReleaseParts.GetManifest and GetSegments.</summary>
	[Serializable]
	[CrudTable]
	public class ForkReleasePart:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long ForkReleasePartNum;
		///<summary>Enum:ForkReleasePartType Which part of the release, and whether the row is its manifest or a segment.</summary>
		public ForkReleasePartType PartType;
		///<summary>The manifest's file name, or the segment's number with four digits from 0001.</summary>
		public string FileName;
		///<summary>The day the row was written.</summary>
		public DateTime DateCreated;
		///<summary>The manifest or the segment as base64.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string RawBase64;

		///<summary></summary>
		public ForkReleasePart Copy() {
			return (ForkReleasePart)this.MemberwiseClone();
		}
	}

	///<summary>The kind of a forkreleasepart row, stored as tinyint(4) only in that table, so it needs no fork-only range (not in ForkEnums). Each
	///value has the DocumentMiscType the same rows had in documentmisc (ForkReleaseParts.GetDocumentMiscType), which step 2026121242 maps.</summary>
	public enum ForkReleasePartType {
		///<summary>0. The program part's manifest (documentmisc type 100, ForkReleaseManifest).</summary>
		ProgramManifest=0,
		///<summary>1. A segment of the program part's archive (documentmisc type 101, ForkReleaseSegment).</summary>
		ProgramSegment=1,
		///<summary>2. The runtime part's manifest (documentmisc type 102, ForkRuntimeManifest).</summary>
		RuntimeManifest=2,
		///<summary>3. A segment of the runtime part's archive (documentmisc type 103, ForkRuntimeSegment).</summary>
		RuntimeSegment=3,
		///<summary>4. The signature of the program part's manifest, made with the office's release key (UPDATE-SVC, docs/specs/update-service.md
		///section 5.4; file name ForkRelease.manifest.sig). Written with the program part by ForkReleaseParts.Replace; never in documentmisc.</summary>
		ProgramManifestSignature=4,
		///<summary>5. The public part of the office's release key (UPDATE-SVC, section 4.4; file name ReleaseKey.txt), one row, written by
		///ForkReleaseParts.ReplaceReleaseKey; never in documentmisc.</summary>
		ReleaseKey=5,
	}
}
