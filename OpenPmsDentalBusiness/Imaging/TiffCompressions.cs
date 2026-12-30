// CLAIM-FILES (docs/specs/claim-attach-files.md, section 3): how the pages of a TIFF are compressed, by its own directory: the OpenPMS API prints a TIFF's pages itself but for the older kinds of fax. An
// untrusted file: nothing outside of it is read, and one that goes round in a circle is not understood.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	public static class TiffCompressions {
		///<summary>Fax of group 3, without the marks at the lines' ends and with them.</summary>
		public const int FAX_GROUP_3_RLE=2;
		public const int FAX_GROUP_3=3;
		private const int TAG_COMPRESSION=259;
		private const int NOT_COMPRESSED=1;
		private const int TYPE_SHORT=3;
		private const int BYTES_OF_ENTRY=12;
		///<summary>More than any file that is attached has.</summary>
		private const int PAGES_MAX=10_000;

		///<summary>One number for each page, in their order. False: the file is not a TIFF that this understands (one of more than 4 GB is not, either).</summary>
		public static bool TryRead(byte[] arrayBytes,out List<int> listCompressions) {
			listCompressions=new List<int>();
			if(arrayBytes.Length<8 || arrayBytes[0]!=arrayBytes[1] || (arrayBytes[0]!=(byte)'I' && arrayBytes[0]!=(byte)'M')) {
				return false;
			}
			bool isLittle=arrayBytes[0]==(byte)'I';
			int ReadShort(long place) => isLittle ? BinaryPrimitives.ReadUInt16LittleEndian(arrayBytes.AsSpan((int)place,2)) : BinaryPrimitives.ReadUInt16BigEndian(arrayBytes.AsSpan((int)place,2));
			long ReadLong(long place) => isLittle ? BinaryPrimitives.ReadUInt32LittleEndian(arrayBytes.AsSpan((int)place,4)) : BinaryPrimitives.ReadUInt32BigEndian(arrayBytes.AsSpan((int)place,4));
			if(ReadShort(2)!=42) {
				return false;
			}
			HashSet<long> hashSetPlaces=new HashSet<long>();
			long placePage=ReadLong(4);
			while(placePage!=0) {
				if(placePage+2>arrayBytes.Length || !hashSetPlaces.Add(placePage) || hashSetPlaces.Count>PAGES_MAX) {
					return false;
				}
				int countEntries=ReadShort(placePage);
				long placeNext=placePage+2+(long)countEntries*BYTES_OF_ENTRY;
				if(placeNext+4>arrayBytes.Length) {
					return false;
				}
				int compression=NOT_COMPRESSED;
				for(int i=0;i<countEntries;i++) {
					long placeEntry=placePage+2+(long)i*BYTES_OF_ENTRY;
					if(ReadShort(placeEntry)==TAG_COMPRESSION) {
						compression=ReadShort(placeEntry+2)==TYPE_SHORT ? ReadShort(placeEntry+8) : (int)Math.Min(ReadLong(placeEntry+8),int.MaxValue);
					}
				}
				listCompressions.Add(compression);
				placePage=ReadLong(placeNext);
			}
			return listCompressions.Count>0;
		}
	}
}
