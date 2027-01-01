// ONE-PATH (docs/specs/one-path-plan.md): which parts of the program can run at all, when its switches are taken as they are at a practice: a condition that is known has one side only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace OpenPmsApi.Tests.DatabasePaths {
	///<summary>A number, true (1), false or null (0), or not known.</summary>
	internal struct KnownValue:IEquatable<KnownValue> {
		public bool IsKnown;
		public long Number;

		public static KnownValue Of(long number) {
			return new KnownValue { IsKnown=true,Number=number };
		}

		public static KnownValue Of(bool isTrue) {
			return Of(isTrue ? 1 : 0);
		}

		public bool Equals(KnownValue other) {
			return IsKnown==other.IsKnown && (!IsKnown || Number==other.Number);
		}

		public override bool Equals(object? obj) {
			return obj is KnownValue knownValue && Equals(knownValue);
		}

		public override int GetHashCode() {
			return IsKnown ? Number.GetHashCode() : -1;
		}
	}

	///<summary>Runs through every method with what is known of the stack and the locals, again and again until no answer changes. Fields are not known, but for those that are named as switches and are only
	///ever set to true: "already loaded" is only ever set to true as well, and is false the first time.</summary>
	internal sealed class KnownValues {
		private readonly ProgramCode _programCode;
		///<summary>By the full name of the method, also of one outside the program: what it answers, by what it is given. Its body does not count.</summary>
		private readonly Dictionary<string,Func<KnownValue[],KnownValue>> _dictSwitches;
		private readonly Func<string,bool> _funcIsSwitch;
		private readonly Dictionary<string,KnownValue> _dictFields=new Dictionary<string,KnownValue>(StringComparer.Ordinal);
		private readonly Dictionary<CodeMethod,HashSet<int>> _dictTargets=new Dictionary<CodeMethod,HashSet<int>>();
		///<summary>What the program puts into each field, while a round is under way.</summary>
		private Dictionary<string,KnownValue> _dictStored=new Dictionary<string,KnownValue>(StringComparer.Ordinal);

		///<param name="funcIsSwitch">Gets Class::field.</param>
		public KnownValues(ProgramCode programCode,Dictionary<string,Func<KnownValue[],KnownValue>> dictSwitches,Func<string,bool> funcIsSwitch) {
			_programCode=programCode;
			_funcIsSwitch=funcIsSwitch;
			_dictSwitches=dictSwitches;
		}

		///<summary>Sets what each method calls and answers.</summary>
		public void FindAll() {
			bool isChanged=true;
			for(int i=0;i<12 && isChanged;i++) {
				isChanged=false;
				_dictStored=new Dictionary<string,KnownValue>(StringComparer.Ordinal);
				foreach(CodeMethod method in _programCode.ListMethods) {
					KnownValue? answerBefore=method.Answer;
					new Walk(this,method).Run();
					isChanged|=!Nullable.Equals(answerBefore,method.Answer);
				}
				foreach(KeyValuePair<string,KnownValue> stored in _dictStored.Where(x => x.Value.Equals(KnownValue.Of(true)) && _funcIsSwitch(x.Key) && _programCode.DictFieldTypes.GetValueOrDefault(x.Key)=="Boolean")) {
					isChanged|=_dictFields.TryAdd(stored.Key,stored.Value);
				}
			}
			if(isChanged) {
				throw new InvalidOperationException("The answers of the program's methods did not settle.");
			}
		}

		private void Store(string field,KnownValue knownValue) {
			_dictStored[field]=_dictStored.TryGetValue(field,out KnownValue before) && !before.Equals(knownValue) ? default : knownValue;
		}

		///<summary>The places in the method that something jumps to.</summary>
		private HashSet<int> GetTargets(CodeMethod method) {
			if(_dictTargets.TryGetValue(method,out HashSet<int>? hashSetTargets)) {
				return hashSetTargets;
			}
			hashSetTargets=new HashSet<int>();
			for(int position=0;position<method.Il!.Length;) {
				OpCode opCode=Instructions.Read(method.Il,ref position);
				hashSetTargets.UnionWith(Instructions.GetTargets(opCode,method.Il,position));
				position+=Instructions.GetSize(opCode,method.Il,position);
			}
			_dictTargets.Add(method,hashSetTargets);
			return hashSetTargets;
		}

		///<summary>What is known at one place of a method, over all ways that lead there.</summary>
		private sealed class State {
			public KnownValue[] ArrayStack=Array.Empty<KnownValue>();
			public KnownValue[] ArrayLocals=Array.Empty<KnownValue>();

			///<summary>False when the other way brought nothing new.</summary>
			public bool Join(List<KnownValue> listStack,KnownValue[] arrayLocals) {
				bool isChanged=false;
				void JoinOne(KnownValue[] arrayValues,IReadOnlyList<KnownValue> listOther) {
					for(int i=0;i<arrayValues.Length && i<listOther.Count;i++) {
						if(arrayValues[i].IsKnown && !arrayValues[i].Equals(listOther[i])) {
							arrayValues[i]=default;
							isChanged=true;
						}
					}
				}
				JoinOne(ArrayStack,listStack);
				JoinOne(ArrayLocals,arrayLocals);
				return isChanged;
			}
		}

		///<summary>Through one method, along every way that can be taken.</summary>
		private sealed class Walk {
			private readonly KnownValues _knownValues;
			private readonly CodeMethod _method;
			private readonly byte[] _il;
			private readonly State?[] _arrayStates;
			private readonly bool[] _arrayRegionsReached;
			///<summary>A local whose address is taken can change anywhere.</summary>
			private readonly bool[] _arrayLocalsOpen;
			private readonly HashSet<int> _hashSetTargets;
			private readonly Queue<int> _queue=new Queue<int>();
			private readonly SortedDictionary<int,CodeCall> _dictCalls=new SortedDictionary<int,CodeCall>();
			private readonly Dictionary<int,(string field,KnownValue knownValue)> _dictStores=new Dictionary<int,(string,KnownValue)>();
			private KnownValue? _answer;
			private List<KnownValue> _listStack=new List<KnownValue>();
			private KnownValue[] _arrayLocals=Array.Empty<KnownValue>();

			public Walk(KnownValues knownValues,CodeMethod method) {
				_knownValues=knownValues;
				_method=method;
				_il=method.Il??Array.Empty<byte>();
				_arrayStates=new State?[_il.Length+1];
				_arrayRegionsReached=new bool[method.ArrayRegions.Length];
				_arrayLocalsOpen=new bool[method.CountLocals];
				_hashSetTargets=method.Il==null ? new HashSet<int>() : knownValues.GetTargets(method);
			}

			public void Run() {
				if(_method.Il==null || _knownValues._dictSwitches.ContainsKey(_method.FullName)) {
					return;
				}
				for(int position=0;position<_il.Length;) {
					OpCode opCode=Instructions.Read(_il,ref position);
					if(opCode==OpCodes.Ldloca_S || opCode==OpCodes.Ldloca) {
						_arrayLocalsOpen[GetIndex(opCode,position)]=true;
					}
					position+=Instructions.GetSize(opCode,_il,position);
				}
				_arrayLocals=_arrayLocalsOpen.Select(x => x ? default : KnownValue.Of(0)).ToArray();
				GoTo(0);
				while(_queue.Count>0) {
					WalkFrom(_queue.Dequeue());
				}
				_method.Answer=_answer;
				_method.ListCalls=_dictCalls.Values.ToList();
				foreach((string field,KnownValue knownValue) in _dictStores.Values) {
					_knownValues.Store(field,knownValue);
				}
			}

			private void GoTo(int position) {
				if(_arrayStates[position]==null) {
					_arrayStates[position]=new State { ArrayStack=_listStack.ToArray(),ArrayLocals=(KnownValue[])_arrayLocals.Clone() };
					_queue.Enqueue(position);
				}
				else if(_arrayStates[position]!.Join(_listStack,_arrayLocals)) {
					_queue.Enqueue(position);
				}
			}

			private void Push(KnownValue knownValue=default) {
				_listStack.Add(knownValue);
			}

			private KnownValue Pop() {
				if(_listStack.Count==0) {
					return default;
				}
				KnownValue knownValue=_listStack[_listStack.Count-1];
				_listStack.RemoveAt(_listStack.Count-1);
				return knownValue;
			}

			///<summary>Of a local.</summary>
			private int GetIndex(OpCode opCode,int position) {
				switch(Instructions.GetSize(opCode,_il,position)) {
					case 0:
						return opCode.Name![opCode.Name.Length-1]-'0';
					case 1:
						return _il[position];
					default:
						return BitConverter.ToUInt16(_il,position);
				}
			}

			private void WalkFrom(int start) {
				_listStack=_arrayStates[start]!.ArrayStack.ToList();
				_arrayLocals=(KnownValue[])_arrayStates[start]!.ArrayLocals.Clone();
				int position=start;
				while(position<_il.Length) {
					if(position!=start && (_arrayStates[position]!=null || _hashSetTargets.Contains(position))) {
						GoTo(position);
						return;
					}
					ReachRegions(position);
					int instruction=position;
					OpCode opCode=Instructions.Read(_il,ref position);
					int argument=position;
					position+=Instructions.GetSize(opCode,_il,argument);
					if(!Step(opCode,instruction,argument)) {
						return;
					}
				}
			}

			///<summary>A catch or a finally can run once its try does.</summary>
			private void ReachRegions(int position) {
				for(int i=0;i<_arrayRegionsReached.Length;i++) {
					ExceptionRegion exceptionRegion=_method.ArrayRegions[i];
					if(_arrayRegionsReached[i] || position<exceptionRegion.TryOffset || position>=exceptionRegion.TryOffset+exceptionRegion.TryLength) {
						continue;
					}
					_arrayRegionsReached[i]=true;
					List<KnownValue> listStack=_listStack;
					KnownValue[] arrayLocals=_arrayLocals;
					_listStack=new List<KnownValue>();
					if(exceptionRegion.Kind==ExceptionRegionKind.Catch || exceptionRegion.Kind==ExceptionRegionKind.Filter) {
						Push();//the exception
					}
					_arrayLocals=new KnownValue[arrayLocals.Length];
					GoTo(exceptionRegion.HandlerOffset);
					if(exceptionRegion.Kind==ExceptionRegionKind.Filter) {
						GoTo(exceptionRegion.FilterOffset);
					}
					_listStack=listStack;
					_arrayLocals=arrayLocals;
				}
			}

			///<summary>False when the next instruction does not follow.</summary>
			private bool Step(OpCode opCode,int instruction,int argument) {
				string name=opCode.Name!;
				if(name.StartsWith("ldc.i4",StringComparison.Ordinal)) {
					Push(KnownValue.Of(name=="ldc.i4.s" ? (sbyte)_il[argument] : name=="ldc.i4" ? BitConverter.ToInt32(_il,argument) : name=="ldc.i4.m1" ? -1 : name[7]-'0'));
					return true;
				}
				switch(name.Split('.')[0]) {
					case "ldnull":
						Push(KnownValue.Of(0));
						return true;
					case "ldloc":
						int indexRead=GetIndex(opCode,argument);
						Push(_arrayLocalsOpen[indexRead] ? default : _arrayLocals[indexRead]);
						return true;
					case "stloc":
						_arrayLocals[GetIndex(opCode,argument)]=Pop();
						return true;
					case "dup":
						KnownValue knownValueTop=Pop();
						Push(knownValueTop);
						Push(knownValueTop);
						return true;
					case "ceq":
					case "cgt":
					case "clt":
					case "and":
					case "or":
						KnownValue right=Pop(),left=Pop();
						Push(Combine(name.Split('.')[0],left,right));
						return true;
					case "conv":
						if(name.StartsWith("conv.i",StringComparison.Ordinal) || name=="conv.u1" || name=="conv.u4") {
							return true;//the numbers here are small
						}
						break;
					case "leave":
						_listStack.Clear();
						GoTo(Instructions.GetTargets(opCode,_il,argument).Single());
						return false;
					case "ret":
						if(!_method.IsVoid) {
							KnownValue knownValueAnswer=Pop();
							_answer=_answer==null || _answer.Value.Equals(knownValueAnswer) ? knownValueAnswer : default(KnownValue);
						}
						return false;
					case "throw":
					case "rethrow":
					case "endfinally":
					case "endfilter":
						return false;
					case "call":
					case "callvirt":
					case "newobj":
					case "ldftn":
					case "ldvirtftn":
						StepCall(name,instruction,argument);
						return true;
					case "calli":
						(int countTaken,bool isVoid)=_method.Type.Assembly.GetIndirect(BitConverter.ToInt32(_il,argument));
						for(int i=0;i<countTaken;i++) {
							Pop();
						}
						if(!isVoid) {
							Push();
						}
						return true;
					case "ldtoken":
						CodeType? type=_knownValues._programCode.FindType(_method.Type.Assembly.GetTypeName(BitConverter.ToInt32(_il,argument)));
						if(type!=null) {
							_dictCalls[instruction]=new CodeCall { Kind=CodeCallKind.TypeOf,TypeMade=type };
						}
						Push();
						return true;
					case "ldfld":
					case "ldsfld":
						if(name=="ldfld") {
							Pop();
						}
						Push(_knownValues._dictFields.GetValueOrDefault(_method.Type.Assembly.GetFieldName(BitConverter.ToInt32(_il,argument))));
						return true;
					case "ldflda":
					case "ldsflda":
					case "stfld":
					case "stsfld":
						bool isStored=name.StartsWith("st",StringComparison.Ordinal);
						KnownValue knownValueStored=isStored ? Pop() : default;
						if(name=="stfld" || name=="ldflda") {
							Pop();
						}
						_dictStores[instruction]=(_method.Type.Assembly.GetFieldName(BitConverter.ToInt32(_il,argument)),knownValueStored);
						if(!isStored) {
							Push();
						}
						return true;
				}
				if(opCode.FlowControl==FlowControl.Branch || opCode.FlowControl==FlowControl.Cond_Branch) {
					return StepBranch(name,opCode,argument);
				}
				for(int i=Instructions.CountTaken(opCode.StackBehaviourPop);i>0;i--) {
					Pop();
				}
				for(int i=Instructions.CountPut(opCode.StackBehaviourPush);i>0;i--) {
					Push();
				}
				return true;
			}

			private static KnownValue Combine(string name,KnownValue left,KnownValue right) {
				if(name=="and" && (left.Equals(KnownValue.Of(0)) || right.Equals(KnownValue.Of(0)))) {
					return KnownValue.Of(0);
				}
				if(!left.IsKnown || !right.IsKnown) {
					return default;
				}
				return name=="and" ? KnownValue.Of(left.Number&right.Number) : name=="or" ? KnownValue.Of(left.Number|right.Number) : KnownValue.Of(Compare(name,left.Number,right.Number));
			}

			private static bool Compare(string name,long left,long right) {
				switch(name) {
					case "ceq":
					case "beq":
						return left==right;
					case "bne":
						return left!=right;
					case "cgt":
					case "bgt":
						return left>right;
					case "bge":
						return left>=right;
					case "clt":
					case "blt":
						return left<right;
					default:
						return left<=right;
				}
			}

			private bool StepBranch(string name,OpCode opCode,int argument) {
				List<int> listTargets=Instructions.GetTargets(opCode,_il,argument).ToList();
				bool? isTaken=null;
				switch(name.Split('.')[0]) {
					case "br":
						isTaken=true;
						break;
					case "brtrue":
					case "brfalse":
						KnownValue condition=Pop();
						if(condition.IsKnown) {
							isTaken=(condition.Number!=0)==name.StartsWith("brtrue",StringComparison.Ordinal);
						}
						break;
					case "switch":
						KnownValue chosen=Pop();
						if(chosen.IsKnown) {
							if(chosen.Number<0 || chosen.Number>=listTargets.Count) {
								return true;
							}
							GoTo(listTargets[(int)chosen.Number]);
							return false;
						}
						break;
					default:
						KnownValue right=Pop(),left=Pop();
						if(left.IsKnown && right.IsKnown) {
							isTaken=Compare(name.Split('.')[0],left.Number,right.Number);
						}
						break;
				}
				if(isTaken!=false) {
					listTargets.ForEach(GoTo);
				}
				return isTaken!=true;
			}

			private void StepCall(string name,int instruction,int argument) {
				MethodName methodName=_method.Type.Assembly.GetMethodName(BitConverter.ToInt32(_il,argument));
				CodeMethod? method=_knownValues._programCode.FindMethod(methodName);
				CodeCall call=new CodeCall { Method=method,Name=methodName.Name,TypeName=methodName.TypeName,CountParameters=methodName.CountParameters,
					Kind=name=="call" ? CodeCallKind.Call : name=="callvirt" ? CodeCallKind.CallVirtual : name=="newobj" ? CodeCallKind.New : CodeCallKind.Delegate };
				if(call.Kind==CodeCallKind.New) {
					call.TypeMade=_knownValues._programCode.FindType(methodName.TypeName);
				}
				_dictCalls[instruction]=call;
				if(call.Kind==CodeCallKind.Delegate) {
					if(name=="ldvirtftn") {
						Pop();
					}
					Push();
					return;
				}
				KnownValue[] arrayArguments=new KnownValue[methodName.CountParameters];
				for(int i=arrayArguments.Length-1;i>=0;i--) {
					arrayArguments[i]=Pop();
				}
				if(call.Kind==CodeCallKind.New) {
					Push();
					return;
				}
				if(methodName.IsInstance) {
					Pop();
				}
				if(methodName.IsVoid) {
					return;
				}
				if(_knownValues._dictSwitches.TryGetValue(method?.FullName??methodName.TypeName+"."+methodName.Name,out Func<KnownValue[],KnownValue>? funcAnswer)) {
					Push(funcAnswer(arrayArguments));
				}
				else if(method?.Answer!=null && !(call.Kind==CodeCallKind.CallVirtual && method.IsVirtual && method.Type.ListDerived.Count>0)) {
					Push(method.Answer.Value);
				}
				else {
					Push();
				}
			}
		}
	}
}
