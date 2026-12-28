// A 16-bit X-ray gets a number and a time of its own at each save, so two sides can never write the same bytes. This is the file without them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ApiTrialTests {
	public static class DicomBytes {
		private const int PREAMBLE=128;
		private const uint META_LENGTH=0x00020000;
		private const uint META_SOP_INSTANCE=0x00020003;
		private const uint SOP_INSTANCE=0x00080018;
		///<summary>The numbers of the file and of its study (a mount's is made from its key), when it was made, and the length of the header, which follows the length of the number.</summary>
		private static readonly HashSet<uint> _hashSetOwn=new HashSet<uint> { META_LENGTH,META_SOP_INSTANCE,0x00080012,0x00080013,SOP_INSTANCE,0x0020000D };
		private static readonly string[] _arrayLongVrs={ "OB","OD","OF","OL","OV","OW","SQ","SV","UC","UN","UR","UT","UV" };

		///<summary>False for a file that is not DICOM as the program writes it (explicit VR, little endian, every length given): it is compared as it is.
		///isOneNumber: the header gives the file the number that its data has.</summary>
		public static bool TryGetWithoutItsOwn(byte[] arrayBytes,out byte[] arrayRest,out bool isOneNumber) {
			arrayRest=Array.Empty<byte>();
			isOneNumber=false;
			if(arrayBytes.Length<PREAMBLE+4 || Encoding.ASCII.GetString(arrayBytes,PREAMBLE,4)!="DICM") {
				return false;
			}
			using MemoryStream memoryStream=new MemoryStream(arrayBytes.Length);
			memoryStream.Write(arrayBytes,0,PREAMBLE+4);
			byte[]? arrayNumberMeta=null;
			byte[]? arrayNumber=null;
			int position=PREAMBLE+4;
			while(position<arrayBytes.Length) {
				if(arrayBytes.Length-position<8) {
					return false;
				}
				ReadOnlySpan<byte> span=arrayBytes.AsSpan(position);
				uint tag=((uint)BinaryPrimitives.ReadUInt16LittleEndian(span)<<16)|BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(2));
				string vr=Encoding.ASCII.GetString(arrayBytes,position+4,2);
				if(!vr.All(char.IsAsciiLetterUpper)) {
					return false;
				}
				bool isLong=_arrayLongVrs.Contains(vr);
				int lengthHeader=isLong ? 12 : 8;
				if(span.Length<lengthHeader) {
					return false;
				}
				long lengthValue=isLong ? BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(8)) : BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(6));
				if(lengthValue>span.Length-lengthHeader) {//0xFFFFFFFF, no length given, among them
					return false;
				}
				int length=lengthHeader+(int)lengthValue;
				if(tag==META_SOP_INSTANCE) {
					arrayNumberMeta=span.Slice(lengthHeader,(int)lengthValue).ToArray();
				}
				if(tag==SOP_INSTANCE) {
					arrayNumber=span.Slice(lengthHeader,(int)lengthValue).ToArray();
				}
				if(!_hashSetOwn.Contains(tag)) {
					memoryStream.Write(arrayBytes,position,length);
				}
				position+=length;
			}
			arrayRest=memoryStream.ToArray();
			isOneNumber=arrayNumber!=null && arrayNumberMeta!=null && arrayNumber.SequenceEqual(arrayNumberMeta);
			return true;
		}
	}
}
