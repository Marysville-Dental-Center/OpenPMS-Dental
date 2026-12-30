// Which areas a method asks about before a place in it: "if(ApiRouting.IsReadRouted(ApiArea.Claims)) { ... return; }" stands before the direct way. A command that comes from behind such a question, while
// the test has the area off, is only there because it is off. For tests only; it is no part of the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace NoDatabaseWatch {
	public static class RoutingQuestions {
		///<summary>How far an answer is followed: MessageReads.IsOn asks MailboxReads.IsOn, which asks ApiRouting.</summary>
		private const int DEPTH_MAX=4;
		///<summary>Bytes of IL: a method that is longer does more than pass a question on.</summary>
		private const int LENGTH_MAX=200;
		private static readonly OpCode[] _arrayOne=new OpCode[256];
		private static readonly OpCode[] _arrayTwo=new OpCode[256];
		private static readonly ConcurrentDictionary<MethodBase,List<(int offset,int area,bool isRead)>> _dictFound=new ConcurrentDictionary<MethodBase,List<(int,int,bool)>>();

		static RoutingQuestions() {
			foreach(FieldInfo fieldInfo in typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static)) {
				OpCode opCode=(OpCode)fieldInfo.GetValue(null)!;
				(opCode.Size==1 ? _arrayOne : _arrayTwo)[opCode.Value&0xFF]=opCode;
			}
		}

		///<summary>The areas asked about before the offset that are off now, with "read" or "saved" behind each. offset below 0: not known, so the whole method.</summary>
		public static List<string> GetAreasOff(MethodBase methodBase,int offset) {
			return _dictFound.GetOrAdd(methodBase,x => Find(x,0)).Where(x => offset<0 || x.offset<offset).Select(x => (area:KnownProgram.ToArea(x.area),x.isRead)).Distinct()
				.Where(x => !KnownProgram.IsOn(x.area,x.isRead)).Select(x => x.area+(x.isRead ? " read" : " saved")).ToList();
		}

		///<summary>Every question of the method about an area, with its place.</summary>
		public static List<(int offset,int area,bool isRead)> Find(MethodBase methodBase,int depth) {
			List<(int offset,int area,bool isRead)> listFound=new List<(int,int,bool)>();
			byte[]? arrayIl=GetIl(methodBase);
			if(arrayIl==null) {
				return listFound;
			}
			int numberLast=-1;
			for(int i=0;i<arrayIl.Length;) {
				int start=i;
				OpCode opCode=arrayIl[i]==0xFE && i+1<arrayIl.Length ? _arrayTwo[arrayIl[i+1]] : _arrayOne[arrayIl[i]];
				i+=opCode.Size;
				if(opCode.OperandType==OperandType.InlineMethod) {
					MethodBase? methodCalled=Resolve(methodBase,BitConverter.ToInt32(arrayIl,i));
					if(methodCalled!=null) {
						AddCall(methodCalled,start,numberLast,depth,listFound);
					}
					numberLast=-1;
				}
				else {
					numberLast=GetNumber(opCode,arrayIl,i)??numberLast;
				}
				i+=GetLength(opCode.OperandType,arrayIl,i);
			}
			return listFound;
		}

		private static void AddCall(MethodBase methodCalled,int offset,int numberLast,int depth,List<(int offset,int area,bool isRead)> listFound) {
			Type? type=methodCalled.DeclaringType;
			if(type==null || !(methodCalled is MethodInfo methodInfo) || KnownProgram.GetOrigin(type.Assembly)==Origin.Framework) {
				return;
			}
			//CacheAbs.FillFromApi asks ApiLists.GetIfOn before a list in memory is filled from the database.
			if(methodInfo.ReturnType!=typeof(bool) && methodCalled.Name!="GetIfOn") {
				return;
			}
			if(type.Name=="ApiRouting") {
				if(numberLast>=0 && methodCalled.GetParameters().Length==1) {
					listFound.Add((offset,numberLast,methodCalled.Name!="IsRouted"));
				}
				return;
			}
			//IsOn, IsRouted, get_IsReadThroughApi: short methods that pass the question on
			if(depth<DEPTH_MAX && (methodCalled.Name.Replace("get_","").StartsWith("Is",StringComparison.Ordinal) || methodCalled.Name=="FillFromApi" || methodCalled.Name=="GetIfOn")
				&& (GetIl(methodCalled)?.Length??int.MaxValue)<LENGTH_MAX) {
				listFound.AddRange(Find(methodCalled,depth+1).Select(x => (offset,x.area,x.isRead)));
			}
		}

		private static byte[]? GetIl(MethodBase methodBase) {
			try {
				return methodBase.GetMethodBody()?.GetILAsByteArray();
			}
			catch(InvalidOperationException) {//made at run time
				return null;
			}
		}

		private static MethodBase? Resolve(MethodBase methodBase,int token) {
			try {
				return methodBase.Module.ResolveMethod(token,methodBase.DeclaringType?.IsGenericType==true ? methodBase.DeclaringType.GetGenericArguments() : null,
					methodBase.IsGenericMethod ? methodBase.GetGenericArguments() : null);
			}
			catch(Exception ex) when(ex is ArgumentException || ex is BadImageFormatException || ex is TypeLoadException || ex is System.IO.IOException) {
				return null;//of an assembly that is not there: no switch of the program
			}
		}

		private static int? GetNumber(OpCode opCode,byte[] arrayIl,int position) {
			if(opCode.Value>=OpCodes.Ldc_I4_0.Value && opCode.Value<=OpCodes.Ldc_I4_8.Value) {
				return opCode.Value-OpCodes.Ldc_I4_0.Value;
			}
			if(opCode==OpCodes.Ldc_I4_S) {
				return arrayIl[position];
			}
			return opCode==OpCodes.Ldc_I4 ? BitConverter.ToInt32(arrayIl,position) : (int?)null;
		}

		private static int GetLength(OperandType operandType,byte[] arrayIl,int position) {
			switch(operandType) {
				case OperandType.InlineNone:
					return 0;
				case OperandType.ShortInlineBrTarget:
				case OperandType.ShortInlineI:
				case OperandType.ShortInlineVar:
					return 1;
				case OperandType.InlineVar:
					return 2;
				case OperandType.InlineI8:
				case OperandType.InlineR:
					return 8;
				case OperandType.InlineSwitch:
					return 4+4*BitConverter.ToInt32(arrayIl,position);
				default:
					return 4;
			}
		}
	}
}
