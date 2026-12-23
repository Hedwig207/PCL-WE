Imports System.Globalization
Imports System.Runtime.CompilerServices
Imports System.Text
Imports System.Text.RegularExpressions

Public Class LuaRuntimeException
    Inherits Exception
    Public Sub New(Message As String)
        MyBase.New(Message)
    End Sub
End Class

Public Class LuaReturnException
    Inherits Exception
    Public ReadOnly Value As Object
    Public Sub New(Value As Object)
        MyBase.New("return")
        Me.Value = Value
    End Sub
End Class

Public Class LuaBreakException
    Inherits Exception
    Public Sub New()
        MyBase.New("break")
    End Sub
End Class

''' <summary>
''' Lua 脚本的资源上限。插件脚本运行在启动器进程内，
''' 必须限制递归深度、执行步数与内存增长，否则一个死循环就能拖死整个启动器。
''' </summary>
Public Module LuaLimits

    ''' <summary>
    ''' 函数调用层级上限。超过后抛出 LuaRuntimeException，
    ''' 而不是让 .NET 抛出无法捕获的 StackOverflowException。
    ''' </summary>
    Public Const MaxCallDepth As Integer = 200

    ''' <summary>
    ''' 单次调用的执行步数上限。每次进入一条语句或一轮循环计为一步。
    ''' </summary>
    Public Const MaxSteps As Long = 20000000

    ''' <summary>
    ''' 单个字符串的最大长度，防止 string.rep 或循环拼接耗尽内存。
    ''' </summary>
    Public Const MaxStringLength As Integer = 4194304

    ''' <summary>
    ''' 单个 table 的最大键值对数量，防止无限增长的容器耗尽内存。
    ''' </summary>
    Public Const MaxTableEntries As Integer = 500000

    ''' <summary>
    ''' 语法嵌套层级上限。括号、table 构造、嵌套语句块都在解析期递归，
    ''' 过深的嵌套会让解析器自身栈溢出，因此在解析阶段就要拦下来。
    ''' </summary>
    Public Const MaxParseDepth As Integer = 200

    ''' <summary>
    ''' 表达式求值嵌套层级上限。像 1+1+1+... 这样的长表达式会生成左倾语法树，
    ''' 求值时同样递归，需要在运行期拦截，否则会以无法捕获的 StackOverflow 结束进程。
    ''' </summary>
    Public Const MaxEvalDepth As Integer = 200

End Module

Public Class LuaTuple
    Public ReadOnly Values As Object()
    Public Sub New(Values As Object())
        Me.Values = If(Values, New Object() {})
    End Sub
End Class

Public Class LuaTable
    Friend ReadOnly Items As New Dictionary(Of Object, Object)
    Public Metatable As LuaTable

    Default Public Property Item(Key As Object) As Object
        Get
            Return GetValue(Key)
        End Get
        Set(Value As Object)
            SetValue(Key, Value)
        End Set
    End Property

    Public Function GetValue(Key As Object) As Object
        If Key Is Nothing Then Return Nothing
        Dim Result As Object = Nothing
        If Items.TryGetValue(LuaUtils.NormalizeKey(Key), Result) Then Return Result
        Return Nothing
    End Function

    Public Sub SetValue(Key As Object, Value As Object)
        If Key Is Nothing Then Throw New LuaRuntimeException("table 的键不能为 nil")
        Dim Normalized As Object = LuaUtils.NormalizeKey(Key)
        If Value Is Nothing Then
            Items.Remove(Normalized)
        Else
            If Not Items.ContainsKey(Normalized) AndAlso Items.Count >= LuaLimits.MaxTableEntries Then
                Throw New LuaRuntimeException("table 的元素数量超过上限（" & LuaLimits.MaxTableEntries & "）")
            End If
            Items(Normalized) = Value
        End If
    End Sub

    Public ReadOnly Property Length As Integer
        Get
            Dim Index As Integer = 0
            Do While Items.ContainsKey(CDbl(Index + 1))
                Index += 1
            Loop
            Return Index
        End Get
    End Property
End Class

Public Class LuaClosure
    Public ReadOnly Params As List(Of String)
    Public ReadOnly HasVararg As Boolean
    Public ReadOnly Body As List(Of LuaNode)
    Public ReadOnly Scope As LuaScope
    Public ReadOnly Name As String

    Public Sub New(Params As List(Of String), HasVararg As Boolean, Body As List(Of LuaNode), Scope As LuaScope, Optional Name As String = "function")
        Me.Params = Params
        Me.HasVararg = HasVararg
        Me.Body = Body
        Me.Scope = Scope
        Me.Name = Name
    End Sub
End Class

Public Class LuaNativeFunction
    Public ReadOnly Name As String
    Public ReadOnly Handler As Func(Of LuaInterpreter, Object(), Object)

    Public Sub New(Name As String, Handler As Func(Of LuaInterpreter, Object(), Object))
        Me.Name = Name
        Me.Handler = Handler
    End Sub
End Class

Public Class LuaScope
    Friend ReadOnly Variables As New Dictionary(Of String, Object)(StringComparer.Ordinal)
    Public ReadOnly Parent As LuaScope
    Public Varargs As Object() = Nothing

    Public Sub New(Optional Parent As LuaScope = Nothing)
        Me.Parent = Parent
    End Sub

    Public Function FindScope(Name As String) As LuaScope
        Dim Current As LuaScope = Me
        Do While Current IsNot Nothing
            If Current.Variables.ContainsKey(Name) Then Return Current
            Current = Current.Parent
        Loop
        Return Nothing
    End Function

    Public Function Has(Name As String) As Boolean
        Return FindScope(Name) IsNot Nothing
    End Function

    Public Function GetValue(Name As String) As Object
        Dim Target As LuaScope = FindScope(Name)
        If Target Is Nothing Then Return Nothing
        Return Target.Variables(Name)
    End Function

    Public Sub Define(Name As String, Value As Object)
        Variables(Name) = Value
    End Sub

    Public Sub SetValue(Name As String, Value As Object)
        Dim Target As LuaScope = FindScope(Name)
        If Target Is Nothing Then
            Variables(Name) = Value
        Else
            Target.Variables(Name) = Value
        End If
    End Sub

    Public Function FindVarargs() As Object()
        Dim Current As LuaScope = Me
        Do While Current IsNot Nothing
            If Current.Varargs IsNot Nothing Then Return Current.Varargs
            Current = Current.Parent
        Loop
        Return Nothing
    End Function
End Class

Public Module LuaUtils

    Public Function NormalizeKey(Key As Object) As Object
        If TypeOf Key Is Integer Then Return CDbl(DirectCast(Key, Integer))
        If TypeOf Key Is Long Then Return CDbl(DirectCast(Key, Long))
        If TypeOf Key Is Single Then Return CDbl(DirectCast(Key, Single))
        If TypeOf Key Is Decimal Then Return CDbl(DirectCast(Key, Decimal))
        Return Key
    End Function

    Public Function IsNumber(Value As Object) As Boolean
        Return TypeOf Value Is Double OrElse TypeOf Value Is Integer OrElse TypeOf Value Is Long OrElse TypeOf Value Is Single OrElse TypeOf Value Is Decimal
    End Function

    Public Function ToNumber(Value As Object) As Double
        If TypeOf Value Is Double Then Return DirectCast(Value, Double)
        If TypeOf Value Is Integer Then Return DirectCast(Value, Integer)
        If TypeOf Value Is Long Then Return DirectCast(Value, Long)
        If TypeOf Value Is Single Then Return DirectCast(Value, Single)
        If TypeOf Value Is Decimal Then Return DirectCast(Value, Decimal)
        If TypeOf Value Is String Then
            Dim Text As String = DirectCast(Value, String).Trim()
            Dim Parsed As Double
            If Double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, Parsed) Then Return Parsed
        End If
        Throw New LuaRuntimeException("尝试对非数字值做算术运算：" & ToDisplayString(Value))
    End Function

    Public Function ToDisplayString(Value As Object) As String
        If Value Is Nothing Then Return "nil"
        If TypeOf Value Is String Then Return DirectCast(Value, String)
        If IsNumber(Value) Then
            Dim Number As Double = ToNumber(Value)
            If Double.IsNaN(Number) Then Return "nan"
            If Double.IsInfinity(Number) Then Return If(Number > 0, "inf", "-inf")
            If Number = Math.Floor(Number) AndAlso Math.Abs(Number) < 1.0E15 Then
                Return Number.ToString("0", CultureInfo.InvariantCulture)
            End If
            Return Number.ToString("G14", CultureInfo.InvariantCulture)
        End If
        If TypeOf Value Is Boolean Then Return If(DirectCast(Value, Boolean), "true", "false")
        If TypeOf Value Is LuaTable Then Return "table: " & RuntimeHelpersHash(Value)
        If TypeOf Value Is LuaClosure OrElse TypeOf Value Is LuaNativeFunction Then Return "function: " & RuntimeHelpersHash(Value)
        If TypeOf Value Is LuaTuple Then
            Dim Parts As New List(Of String)
            For Each Item As Object In DirectCast(Value, LuaTuple).Values
                Parts.Add(ToDisplayString(Item))
            Next
            Return String.Join(" ", Parts)
        End If
        Return Convert.ToString(Value, CultureInfo.InvariantCulture)
    End Function

    Private Function RuntimeHelpersHash(Value As Object) As String
        Return RuntimeHelpers.GetHashCode(Value).ToString("X4", CultureInfo.InvariantCulture)
    End Function

    Public Function Truthy(Value As Object) As Boolean
        If Value Is Nothing Then Return False
        If TypeOf Value Is Boolean Then Return DirectCast(Value, Boolean)
        Return True
    End Function

    Public Function Pack(Value As Object) As LuaTuple
        If TypeOf Value Is LuaTuple Then Return DirectCast(Value, LuaTuple)
        Return New LuaTuple(New Object() {Value})
    End Function

End Module

Public Class LuaToken
    Public Property Kind As String
    Public Property Text As String
    Public Property Number As Double
    Public Property Line As Integer
End Class

Public Class LuaLexer

    Private Shared ReadOnly Keywords As New HashSet(Of String)(StringComparer.Ordinal) From {
        "and", "break", "do", "else", "elseif", "end", "false", "for", "function", "goto",
        "if", "in", "local", "nil", "not", "or", "repeat", "return", "then", "true", "until", "while"
    }

    Private ReadOnly Source As String
    Private Position As Integer = 0
    Private CurrentLine As Integer = 1

    Public Sub New(Source As String)
        Me.Source = If(Source, "")
    End Sub

    Public Function Tokenize() As List(Of LuaToken)
        Dim Result As New List(Of LuaToken)
        Do
            SkipBlank()
            If Position >= Source.Length Then Exit Do
            Dim Line As Integer = CurrentLine
            Dim C As Char = Source(Position)
            If Char.IsLetter(C) OrElse C = "_"c Then
                ReadName(Result, Line)
            ElseIf Char.IsDigit(C) OrElse (C = "."c AndAlso Position + 1 < Source.Length AndAlso Char.IsDigit(Source(Position + 1))) Then
                ReadNumber(Result, Line)
            ElseIf C = "'"c OrElse C = """"c Then
                ReadShortString(Result, Line, C)
            ElseIf C = "["c AndAlso IsLongBracket() Then
                ReadLongString(Result, Line)
            Else
                ReadSymbol(Result, Line)
            End If
        Loop
        Result.Add(New LuaToken With {.Kind = "eof", .Text = "<eof>", .Line = CurrentLine})
        Return Result
    End Function

    Private Sub SkipBlank()
        Do
            Do While Position < Source.Length
                Dim C As Char = Source(Position)
                If C = " "c OrElse C = ChrW(9) OrElse C = ChrW(13) OrElse C = ChrW(10) Then
                    If C = ChrW(10) Then CurrentLine += 1
                    Position += 1
                Else
                    Exit Do
                End If
            Loop
            If Position >= Source.Length Then Exit Do
            If Source(Position) = "-"c AndAlso Position + 1 < Source.Length AndAlso Source(Position + 1) = "-"c Then
                Position += 2
                If IsLongBracket() Then
                    ReadLongBracketContent()
                Else
                    Do While Position < Source.Length AndAlso Source(Position) <> ChrW(10)
                        Position += 1
                    Loop
                End If
            Else
                Exit Do
            End If
        Loop
    End Sub

    Private Function IsLongBracket() As Boolean
        If Position >= Source.Length OrElse Source(Position) <> "["c Then Return False
        Dim P As Integer = Position + 1
        Do While P < Source.Length AndAlso Source(P) = "="c
            P += 1
        Loop
        Return P < Source.Length AndAlso Source(P) = "["c
    End Function

    Private Function ReadLongBracketContent() As String
        Position += 1
        Dim Level As Integer = 0
        Do While Position < Source.Length AndAlso Source(Position) = "="c
            Level += 1
            Position += 1
        Loop
        Position += 1
        If Position < Source.Length AndAlso Source(Position) = ChrW(13) Then Position += 1
        If Position < Source.Length AndAlso Source(Position) = ChrW(10) Then
            Position += 1
            CurrentLine += 1
        End If
        Dim Start As Integer = Position
        Dim Closing As String = "]" & New String("="c, Level) & "]"
        Dim EndIndex As Integer = Source.IndexOf(Closing, Position, StringComparison.Ordinal)
        If EndIndex < 0 Then Throw New LuaRuntimeException("第 " & CurrentLine & " 行：长字符串未闭合")
        Dim Content As String = Source.Substring(Start, EndIndex - Start)
        For Each Ch As Char In Content
            If Ch = ChrW(10) Then CurrentLine += 1
        Next
        Position = EndIndex + Closing.Length
        Return Content
    End Function

    Private Sub ReadName(Tokens As List(Of LuaToken), Line As Integer)
        Dim Start As Integer = Position
        Do While Position < Source.Length AndAlso (Char.IsLetterOrDigit(Source(Position)) OrElse Source(Position) = "_"c)
            Position += 1
        Loop
        Dim Text As String = Source.Substring(Start, Position - Start)
        Tokens.Add(New LuaToken With {.Kind = If(Keywords.Contains(Text), "keyword", "name"), .Text = Text, .Line = Line})
    End Sub

    Private Sub ReadNumber(Tokens As List(Of LuaToken), Line As Integer)
        Dim Start As Integer = Position
        Dim IsHex As Boolean = False
        If Position + 1 < Source.Length AndAlso Source(Position) = "0"c AndAlso (Source(Position + 1) = "x"c OrElse Source(Position + 1) = "X"c) Then
            IsHex = True
            Position += 2
        End If
        Do While Position < Source.Length
            Dim C As Char = Source(Position)
            If IsHex Then
                If Uri.IsHexDigit(C) Then
                    Position += 1
                Else
                    Exit Do
                End If
            ElseIf Char.IsDigit(C) OrElse C = "."c OrElse C = "e"c OrElse C = "E"c OrElse
               (C = "-"c AndAlso Position > Start AndAlso (Source(Position - 1) = "e"c OrElse Source(Position - 1) = "E"c)) OrElse
               (C = "+"c AndAlso Position > Start AndAlso (Source(Position - 1) = "e"c OrElse Source(Position - 1) = "E"c)) Then
                Position += 1
            Else
                Exit Do
            End If
        Loop
        Dim Text As String = Source.Substring(Start, Position - Start)
        Dim Value As Double = 0
        If IsHex Then
            Value = Convert.ToInt64(Text.Substring(2), 16)
        ElseIf Not Double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, Value) Then
            Throw New LuaRuntimeException("第 " & Line & " 行：无法识别的数字 " & Text)
        End If
        Tokens.Add(New LuaToken With {.Kind = "number", .Text = Text, .Number = Value, .Line = Line})
    End Sub

    Private Sub ReadShortString(Tokens As List(Of LuaToken), Line As Integer, Quote As Char)
        Position += 1
        Dim Builder As New StringBuilder()
        Do While Position < Source.Length
            Dim C As Char = Source(Position)
            If C = Quote Then
                Position += 1
                Tokens.Add(New LuaToken With {.Kind = "string", .Text = Builder.ToString(), .Line = Line})
                Return
            ElseIf C = ChrW(10) Then
                Throw New LuaRuntimeException("第 " & Line & " 行：字符串未闭合")
            ElseIf C = "\"c Then
                Position += 1
                If Position >= Source.Length Then Exit Do
                Dim E As Char = Source(Position)
                Select Case E
                    Case "n"c
                        Builder.Append(ChrW(10))
                        Position += 1
                    Case "r"c
                        Builder.Append(ChrW(13))
                        Position += 1
                    Case "t"c
                        Builder.Append(ChrW(9))
                        Position += 1
                    Case "a"c
                        Builder.Append(ChrW(7))
                        Position += 1
                    Case "b"c
                        Builder.Append(ChrW(8))
                        Position += 1
                    Case "f"c
                        Builder.Append(ChrW(12))
                        Position += 1
                    Case "v"c
                        Builder.Append(ChrW(11))
                        Position += 1
                    Case "\"c, """"c, "'"c
                        Builder.Append(E)
                        Position += 1
                    Case "x"c
                        Dim Code As Integer = 0
                        If Position + 2 < Source.Length AndAlso Integer.TryParse(Source.Substring(Position + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, Code) Then
                            Builder.Append(ChrW(Code))
                            Position += 3
                        Else
                            Builder.Append("x"c)
                            Position += 1
                        End If
                    Case "z"c
                        Position += 1
                        Do While Position < Source.Length AndAlso Char.IsWhiteSpace(Source(Position))
                            If Source(Position) = ChrW(10) Then CurrentLine += 1
                            Position += 1
                        Loop
                    Case ChrW(10)
                        Builder.Append(ChrW(10))
                        CurrentLine += 1
                        Position += 1
                    Case ChrW(13)
                        Builder.Append(ChrW(13))
                        Position += 1
                    Case Else
                        If Char.IsDigit(E) Then
                            Dim Digits As String = ""
                            Do While Position < Source.Length AndAlso Char.IsDigit(Source(Position)) AndAlso Digits.Length < 3
                                Digits &= Source(Position)
                                Position += 1
                            Loop
                            Builder.Append(ChrW(Integer.Parse(Digits, CultureInfo.InvariantCulture)))
                        Else
                            Builder.Append(E)
                            Position += 1
                        End If
                End Select
            Else
                If C <> ChrW(13) Then Builder.Append(C)
                Position += 1
            End If
        Loop
        Throw New LuaRuntimeException("第 " & Line & " 行：字符串未闭合")
    End Sub

    Private Sub ReadLongString(Tokens As List(Of LuaToken), Line As Integer)
        Tokens.Add(New LuaToken With {.Kind = "string", .Text = ReadLongBracketContent(), .Line = Line})
    End Sub

    Private Sub ReadSymbol(Tokens As List(Of LuaToken), Line As Integer)
        Dim C As Char = Source(Position)
        Dim Two As String = If(Position + 1 < Source.Length, Source.Substring(Position, 2), "")
        Dim Three As String = If(Position + 2 < Source.Length, Source.Substring(Position, 3), "")
        If Three = "..." Then
            Position += 3
            Tokens.Add(New LuaToken With {.Kind = "symbol", .Text = "...", .Line = Line})
            Return
        End If
        If Two = "==" OrElse Two = "~=" OrElse Two = "<=" OrElse Two = ">=" OrElse Two = ".." OrElse Two = "::" Then
            Position += 2
            Tokens.Add(New LuaToken With {.Kind = "symbol", .Text = Two, .Line = Line})
            Return
        End If
        If "+-*/%^#=<>;:,(){}[].".IndexOf(C) >= 0 Then
            Position += 1
            Tokens.Add(New LuaToken With {.Kind = "symbol", .Text = C.ToString(), .Line = Line})
            Return
        End If
        Throw New LuaRuntimeException("第 " & Line & " 行：无法识别的字符 " & C)
    End Sub

End Class

Public MustInherit Class LuaNode
    Public Property Line As Integer
End Class

Public Class LuaNilNode
    Inherits LuaNode
End Class

Public Class LuaConstNode
    Inherits LuaNode
    Public Property Value As Object
End Class

Public Class LuaVarargNode
    Inherits LuaNode
End Class

Public Class LuaParenNode
    Inherits LuaNode
    Public Property Inner As LuaNode
End Class

Public Class LuaVarNode
    Inherits LuaNode
    Public Property Name As String
End Class

Public Class LuaIndexNode
    Inherits LuaNode
    Public Property Target As LuaNode
    Public Property Key As LuaNode
End Class

Public Class LuaCallNode
    Inherits LuaNode
    Public Property Target As LuaNode
    Public Property Args As List(Of LuaNode)
End Class

Public Class LuaMethodCallNode
    Inherits LuaNode
    Public Property Target As LuaNode
    Public Property Method As String
    Public Property Args As List(Of LuaNode)
End Class

Public Class LuaUnaryNode
    Inherits LuaNode
    Public Property Op As String
    Public Property Operand As LuaNode
End Class

Public Class LuaBinaryNode
    Inherits LuaNode
    Public Property Op As String
    Public Property Left As LuaNode
    Public Property Right As LuaNode
End Class

Public Class LuaTableField
    Public Property Key As LuaNode
    Public Property Value As LuaNode
End Class

Public Class LuaTableNode
    Inherits LuaNode
    Public Property Fields As New List(Of LuaTableField)
End Class

Public Class LuaFunctionNode
    Inherits LuaNode
    Public Property Params As New List(Of String)
    Public Property HasVararg As Boolean
    Public Property Body As New List(Of LuaNode)
End Class

Public Class LuaLocalStmt
    Inherits LuaNode
    Public Property Names As New List(Of String)
    Public Property Values As New List(Of LuaNode)
End Class

Public Class LuaAssignStmt
    Inherits LuaNode
    Public Property Targets As New List(Of LuaNode)
    Public Property Values As New List(Of LuaNode)
End Class

Public Class LuaCallStmt
    Inherits LuaNode
    Public Property CallExpr As LuaNode
End Class

Public Class LuaIfBranch
    Public Property Condition As LuaNode
    Public Property Body As New List(Of LuaNode)
End Class

Public Class LuaIfStmt
    Inherits LuaNode
    Public Property Branches As New List(Of LuaIfBranch)
    Public Property ElseBody As New List(Of LuaNode)
End Class

Public Class LuaWhileStmt
    Inherits LuaNode
    Public Property Condition As LuaNode
    Public Property Body As New List(Of LuaNode)
End Class

Public Class LuaRepeatStmt
    Inherits LuaNode
    Public Property Condition As LuaNode
    Public Property Body As New List(Of LuaNode)
End Class

Public Class LuaForNumStmt
    Inherits LuaNode
    Public Property Name As String
    Public Property StartExpr As LuaNode
    Public Property LimitExpr As LuaNode
    Public Property StepExpr As LuaNode
    Public Property Body As New List(Of LuaNode)
End Class

Public Class LuaForInStmt
    Inherits LuaNode
    Public Property Names As New List(Of String)
    Public Property Exprs As New List(Of LuaNode)
    Public Property Body As New List(Of LuaNode)
End Class

Public Class LuaDoStmt
    Inherits LuaNode
    Public Property Body As New List(Of LuaNode)
End Class

Public Class LuaReturnStmt
    Inherits LuaNode
    Public Property Values As New List(Of LuaNode)
End Class

Public Class LuaBreakStmt
    Inherits LuaNode
End Class

Public Class LuaFunctionStmt
    Inherits LuaNode
    Public Property Target As LuaNode
    Public Property IsMethod As Boolean
    Public Property Func As LuaFunctionNode
End Class

Public Class LuaLocalFunctionStmt
    Inherits LuaNode
    Public Property Name As String
    Public Property Func As LuaFunctionNode
End Class

Public Class LuaParser

    Private ReadOnly Tokens As List(Of LuaToken)
    Private Index As Integer = 0
    Private Depth As Integer = 0

    Public Sub New(Tokens As List(Of LuaToken))
        Me.Tokens = Tokens
    End Sub

    Private ReadOnly Property Current As LuaToken
        Get
            Return Tokens(Index)
        End Get
    End Property

    Private Function Peek(Offset As Integer) As LuaToken
        Dim Target As Integer = Index + Offset
        If Target >= Tokens.Count Then Return Tokens(Tokens.Count - 1)
        Return Tokens(Target)
    End Function

    Private Function Advance() As LuaToken
        Dim Token As LuaToken = Current
        If Index < Tokens.Count - 1 Then Index += 1
        Return Token
    End Function

    Private Function Check(Kind As String, Text As String) As Boolean
        Dim Token As LuaToken = Current
        If Token.Kind = "eof" Then Return False
        If Kind = "symbol" OrElse Kind = "keyword" Then
            Return Token.Text = Text
        End If
        Return Token.Kind = Kind
    End Function

    Private Function Match(Kind As String, Text As String) As Boolean
        If Check(Kind, Text) Then
            Advance()
            Return True
        End If
        Return False
    End Function

    Private Function MatchName(Text As String) As Boolean
        If Current.Kind = "name" AndAlso Current.Text = Text Then
            Advance()
            Return True
        End If
        Return False
    End Function

    Private Sub Expect(Kind As String, Text As String)
        If Not Match(Kind, Text) Then
            Throw New LuaRuntimeException("第 " & Current.Line & " 行：语法错误，期望 '" & Text & "'，实际为 '" & Current.Text & "'")
        End If
    End Sub

    Private Function ExpectName() As String
        If Current.Kind <> "name" Then
            Throw New LuaRuntimeException("第 " & Current.Line & " 行：语法错误，期望标识符，实际为 '" & Current.Text & "'")
        End If
        Dim Text As String = Current.Text
        Advance()
        Return Text
    End Function

    Public Function ParseChunk() As List(Of LuaNode)
        Dim Body As List(Of LuaNode) = ParseBlock()
        If Current.Kind <> "eof" Then
            Throw New LuaRuntimeException("第 " & Current.Line & " 行：多余的 '" & Current.Text & "'")
        End If
        Return Body
    End Function

    Private Function ParseBlock() As List(Of LuaNode)
        Depth += 1
        If Depth > LuaLimits.MaxParseDepth Then
            Depth -= 1
            Throw New LuaRuntimeException("第 " & Current.Line & " 行：语法嵌套层级超过上限（" & LuaLimits.MaxParseDepth & "）")
        End If
        Try
            Dim Body As New List(Of LuaNode)
            Do
                If Current.Kind = "eof" Then Exit Do
                If Current.Text = "end" OrElse Current.Text = "else" OrElse Current.Text = "elseif" OrElse Current.Text = "until" Then Exit Do
                Dim Statement As LuaNode = ParseStatement()
                If Statement IsNot Nothing Then Body.Add(Statement)
                If TypeOf Statement Is LuaReturnStmt OrElse TypeOf Statement Is LuaBreakStmt Then Exit Do
            Loop
            Return Body
        Finally
            Depth -= 1
        End Try
    End Function

    Private Function ParseStatement() As LuaNode
        Dim Token As LuaToken = Current
        If Token.Kind = "symbol" AndAlso Token.Text = ";" Then
            Advance()
            Return Nothing
        End If
        If Token.Kind = "keyword" Then
            Select Case Token.Text
                Case "local"
                    Advance()
                    Return ParseLocal()
                Case "if"
                    Advance()
                    Return ParseIf(Token.Line)
                Case "while"
                    Advance()
                    Return ParseWhile(Token.Line)
                Case "repeat"
                    Advance()
                    Return ParseRepeat(Token.Line)
                Case "for"
                    Advance()
                    Return ParseFor(Token.Line)
                Case "do"
                    Advance()
                    Dim Body As List(Of LuaNode) = ParseBlock()
                    Expect("keyword", "end")
                    Return New LuaDoStmt With {.Body = Body, .Line = Token.Line}
                Case "function"
                    Advance()
                    Return ParseFunctionStatement(Token.Line)
                Case "return"
                    Advance()
                    Dim Values As List(Of LuaNode) = ParseExprList()
                    Match("symbol", ";")
                    Return New LuaReturnStmt With {.Values = Values, .Line = Token.Line}
                Case "break"
                    Advance()
                    Match("symbol", ";")
                    Return New LuaBreakStmt With {.Line = Token.Line}
            End Select
        End If
        Dim Expression As LuaNode = ParseSuffixedExpression()
        If Check("symbol", "=") OrElse Check("symbol", ",") Then
            Dim Targets As New List(Of LuaNode) From {Expression}
            Do While Match("symbol", ",")
                Targets.Add(ParseSuffixedExpression())
            Loop
            Expect("symbol", "=")
            Dim Values As List(Of LuaNode) = ParseExprList()
            Return New LuaAssignStmt With {.Targets = Targets, .Values = Values, .Line = Token.Line}
        End If
        If Not (TypeOf Expression Is LuaCallNode OrElse TypeOf Expression Is LuaMethodCallNode) Then
            Throw New LuaRuntimeException("第 " & Token.Line & " 行：该表达式不能作为语句")
        End If
        Return New LuaCallStmt With {.CallExpr = Expression, .Line = Token.Line}
    End Function

    Private Function ParseLocal() As LuaNode
        If Match("keyword", "function") Then
            Dim Name As String = ExpectName()
            Dim Func As LuaFunctionNode = ParseFunctionBody(Name)
            Return New LuaLocalFunctionStmt With {.Name = Name, .Func = Func}
        End If
        Dim Names As New List(Of String)
        Do
            Names.Add(ExpectName())
            If Match("symbol", "<") Then
                ExpectName()
                Expect("symbol", ">")
            End If
        Loop While Match("symbol", ",")
        Dim Values As New List(Of LuaNode)
        If Match("symbol", "=") Then Values = ParseExprList()
        Return New LuaLocalStmt With {.Names = Names, .Values = Values}
    End Function

    Private Function ParseIf(Line As Integer) As LuaNode
        Dim Branches As New List(Of LuaIfBranch)
        Dim ElseBody As New List(Of LuaNode)
        Dim Condition As LuaNode = ParseExpression()
        Expect("keyword", "then")
        Dim Body As List(Of LuaNode) = ParseBlock()
        Branches.Add(New LuaIfBranch With {.Condition = Condition, .Body = Body})
        Do While Match("keyword", "elseif")
            Condition = ParseExpression()
            Expect("keyword", "then")
            Body = ParseBlock()
            Branches.Add(New LuaIfBranch With {.Condition = Condition, .Body = Body})
        Loop
        If Match("keyword", "else") Then ElseBody = ParseBlock()
        Expect("keyword", "end")
        Return New LuaIfStmt With {.Branches = Branches, .ElseBody = ElseBody, .Line = Line}
    End Function

    Private Function ParseWhile(Line As Integer) As LuaNode
        Dim Condition As LuaNode = ParseExpression()
        Expect("keyword", "do")
        Dim Body As List(Of LuaNode) = ParseBlock()
        Expect("keyword", "end")
        Return New LuaWhileStmt With {.Condition = Condition, .Body = Body, .Line = Line}
    End Function

    Private Function ParseRepeat(Line As Integer) As LuaNode
        Dim Body As List(Of LuaNode) = ParseBlock()
        Expect("keyword", "until")
        Dim Condition As LuaNode = ParseExpression()
        Return New LuaRepeatStmt With {.Condition = Condition, .Body = Body, .Line = Line}
    End Function

    Private Function ParseFor(Line As Integer) As LuaNode
        Dim FirstName As String = ExpectName()
        If Match("symbol", "=") Then
            Dim StartExpr As LuaNode = ParseExpression()
            Expect("symbol", ",")
            Dim LimitExpr As LuaNode = ParseExpression()
            Dim StepExpr As LuaNode = Nothing
            If Match("symbol", ",") Then StepExpr = ParseExpression()
            Expect("keyword", "do")
            Dim Body As List(Of LuaNode) = ParseBlock()
            Expect("keyword", "end")
            Return New LuaForNumStmt With {.Name = FirstName, .StartExpr = StartExpr, .LimitExpr = LimitExpr, .StepExpr = StepExpr, .Body = Body, .Line = Line}
        End If
        Dim Names As New List(Of String) From {FirstName}
        Do While Match("symbol", ",")
            Names.Add(ExpectName())
        Loop
        Expect("keyword", "in")
        Dim Exprs As List(Of LuaNode) = ParseExprList()
        Expect("keyword", "do")
        Dim LoopBody As List(Of LuaNode) = ParseBlock()
        Expect("keyword", "end")
        Return New LuaForInStmt With {.Names = Names, .Exprs = Exprs, .Body = LoopBody, .Line = Line}
    End Function

    Private Function ParseFunctionStatement(Line As Integer) As LuaNode
        Dim Target As LuaNode = New LuaVarNode With {.Name = ExpectName(), .Line = Line}
        Dim IsMethod As Boolean = False
        Do
            If Match("symbol", ".") Then
                Target = New LuaIndexNode With {.Target = Target, .Key = New LuaConstNode With {.Value = ExpectName(), .Line = Line}, .Line = Line}
            ElseIf Match("symbol", ":") Then
                Target = New LuaIndexNode With {.Target = Target, .Key = New LuaConstNode With {.Value = ExpectName(), .Line = Line}, .Line = Line}
                IsMethod = True
                Exit Do
            Else
                Exit Do
            End If
        Loop
        Dim Func As LuaFunctionNode = ParseFunctionBody("function")
        Return New LuaFunctionStmt With {.Target = Target, .IsMethod = IsMethod, .Func = Func, .Line = Line}
    End Function

    Private Function ParseFunctionBody(Name As String) As LuaFunctionNode
        Expect("symbol", "(")
        Dim Params As New List(Of String)
        Dim HasVararg As Boolean = False
        If Not Check("symbol", ")") Then
            Do
                If Match("symbol", "...") Then
                    HasVararg = True
                    Exit Do
                End If
                Params.Add(ExpectName())
            Loop While Match("symbol", ",")
        End If
        Expect("symbol", ")")
        Dim Body As List(Of LuaNode) = ParseBlock()
        Expect("keyword", "end")
        Return New LuaFunctionNode With {.Params = Params, .HasVararg = HasVararg, .Body = Body}
    End Function

    Private Function ParseExprList() As List(Of LuaNode)
        Dim Values As New List(Of LuaNode)
        If Check("keyword", "end") OrElse Check("keyword", "until") OrElse Check("symbol", ")") OrElse Check("symbol", "}") OrElse Check("symbol", ";") OrElse Current.Kind = "eof" Then Return Values
        Values.Add(ParseExpression())
        Do While Match("symbol", ",")
            If Check("keyword", "end") OrElse Check("keyword", "until") OrElse Check("symbol", ")") OrElse Check("symbol", "}") Then Exit Do
            Values.Add(ParseExpression())
        Loop
        Return Values
    End Function

    Private Function ParseExpression() As LuaNode
        Depth += 1
        If Depth > LuaLimits.MaxParseDepth Then
            Depth -= 1
            Throw New LuaRuntimeException("第 " & Current.Line & " 行：语法嵌套层级超过上限（" & LuaLimits.MaxParseDepth & "）")
        End If
        Try
            Return ParseOr()
        Finally
            Depth -= 1
        End Try
    End Function

    Private Function ParseOr() As LuaNode
        Dim Left As LuaNode = ParseAnd()
        Do While Match("keyword", "or")
            Dim Right As LuaNode = ParseAnd()
            Left = New LuaBinaryNode With {.Op = "or", .Left = Left, .Right = Right, .Line = Left.Line}
        Loop
        Return Left
    End Function

    Private Function ParseAnd() As LuaNode
        Dim Left As LuaNode = ParseCompare()
        Do While Match("keyword", "and")
            Dim Right As LuaNode = ParseCompare()
            Left = New LuaBinaryNode With {.Op = "and", .Left = Left, .Right = Right, .Line = Left.Line}
        Loop
        Return Left
    End Function

    Private Function ParseCompare() As LuaNode
        Dim Left As LuaNode = ParseConcat()
        Do
            Dim Op As String = Nothing
            Select Case Current.Text
                Case "==", "~=", "<", ">", "<=", ">="
                    If Current.Kind = "symbol" Then Op = Current.Text
            End Select
            If Op Is Nothing Then Exit Do
            Advance()
            Dim Right As LuaNode = ParseConcat()
            Left = New LuaBinaryNode With {.Op = Op, .Left = Left, .Right = Right, .Line = Left.Line}
        Loop
        Return Left
    End Function

    Private Function ParseConcat() As LuaNode
        Dim Left As LuaNode = ParseAdditive()
        If Match("symbol", "..") Then
            Dim Right As LuaNode = ParseConcat()
            Return New LuaBinaryNode With {.Op = "..", .Left = Left, .Right = Right, .Line = Left.Line}
        End If
        Return Left
    End Function

    Private Function ParseAdditive() As LuaNode
        Dim Left As LuaNode = ParseMultiplicative()
        Do
            Dim Op As String = Nothing
            If Current.Kind = "symbol" AndAlso (Current.Text = "+" OrElse Current.Text = "-") Then Op = Current.Text
            If Op Is Nothing Then Exit Do
            Advance()
            Dim Right As LuaNode = ParseMultiplicative()
            Left = New LuaBinaryNode With {.Op = Op, .Left = Left, .Right = Right, .Line = Left.Line}
        Loop
        Return Left
    End Function

    Private Function ParseMultiplicative() As LuaNode
        Dim Left As LuaNode = ParseUnary()
        Do
            Dim Op As String = Nothing
            If Current.Kind = "symbol" AndAlso (Current.Text = "*" OrElse Current.Text = "/" OrElse Current.Text = "%") Then Op = Current.Text
            If Op Is Nothing Then Exit Do
            Advance()
            Dim Right As LuaNode = ParseUnary()
            Left = New LuaBinaryNode With {.Op = Op, .Left = Left, .Right = Right, .Line = Left.Line}
        Loop
        Return Left
    End Function

    Private Function ParseUnary() As LuaNode
        If Current.Kind = "keyword" AndAlso Current.Text = "not" Then
            Dim Line As Integer = Current.Line
            Advance()
            Return New LuaUnaryNode With {.Op = "not", .Operand = ParseUnary(), .Line = Line}
        End If
        If Current.Kind = "symbol" AndAlso (Current.Text = "-" OrElse Current.Text = "#") Then
            Dim Line As Integer = Current.Line
            Dim Op As String = Current.Text
            Advance()
            Return New LuaUnaryNode With {.Op = Op, .Operand = ParseUnary(), .Line = Line}
        End If
        Return ParsePower()
    End Function

    Private Function ParsePower() As LuaNode
        Dim Left As LuaNode = ParsePrimary()
        If Match("symbol", "^") Then
            Dim Right As LuaNode = ParseUnary()
            Return New LuaBinaryNode With {.Op = "^", .Left = Left, .Right = Right, .Line = Left.Line}
        End If
        Return Left
    End Function

    Private Function ParsePrimary() As LuaNode
        Dim Token As LuaToken = Current
        If Token.Kind = "number" Then
            Advance()
            Return New LuaConstNode With {.Value = Token.Number, .Line = Token.Line}
        End If
        If Token.Kind = "string" Then
            Advance()
            Return New LuaConstNode With {.Value = Token.Text, .Line = Token.Line}
        End If
        If Token.Kind = "keyword" Then
            Select Case Token.Text
                Case "nil"
                    Advance()
                    Return New LuaNilNode With {.Line = Token.Line}
                Case "true"
                    Advance()
                    Return New LuaConstNode With {.Value = True, .Line = Token.Line}
                Case "false"
                    Advance()
                    Return New LuaConstNode With {.Value = False, .Line = Token.Line}
                Case "function"
                    Advance()
                    Dim Func As LuaFunctionNode = ParseFunctionBody("function")
                    Func.Line = Token.Line
                    Return Func
                Case "not"
                    Return ParseUnary()
            End Select
        End If
        If Token.Kind = "symbol" AndAlso Token.Text = "..." Then
            Advance()
            Return New LuaVarargNode With {.Line = Token.Line}
        End If
        If Token.Kind = "symbol" AndAlso Token.Text = "{" Then
            Return ParseTableConstructor()
        End If
        Return ParseSuffixedExpression()
    End Function

    Private Function ParseTableConstructor() As LuaNode
        Dim Line As Integer = Current.Line
        Expect("symbol", "{")
        Dim Node As New LuaTableNode With {.Line = Line}
        Do
            If Check("symbol", "}") Then Exit Do
            Dim Field As New LuaTableField
            If Match("symbol", "[") Then
                Field.Key = ParseExpression()
                Expect("symbol", "]")
                Expect("symbol", "=")
                Field.Value = ParseExpression()
            Else
                Dim Saved As Integer = Index
                If Current.Kind = "name" AndAlso Peek(1).Kind = "symbol" AndAlso Peek(1).Text = "=" Then
                    Field.Key = New LuaConstNode With {.Value = Current.Text, .Line = Current.Line}
                    Advance()
                    Advance()
                    Field.Value = ParseExpression()
                Else
                    Index = Saved
                    Field.Value = ParseExpression()
                End If
            End If
            Node.Fields.Add(Field)
            If Not Match("symbol", ",") Then Match("symbol", ";")
        Loop
        Expect("symbol", "}")
        Return Node
    End Function

    Private Function ParseSuffixedExpression() As LuaNode
        Dim Expression As LuaNode
        If Current.Kind = "name" Then
            Expression = New LuaVarNode With {.Name = Current.Text, .Line = Current.Line}
            Advance()
        ElseIf Current.Kind = "symbol" AndAlso Current.Text = "(" Then
            Advance()
            Dim Inner As LuaNode = ParseExpression()
            Expect("symbol", ")")
            Expression = New LuaParenNode With {.Inner = Inner, .Line = Inner.Line}
        Else
            Throw New LuaRuntimeException("第 " & Current.Line & " 行：语法错误，意外的 '" & Current.Text & "'")
        End If
        Do
            If Match("symbol", ".") Then
                Dim Name As String = ExpectName()
                Expression = New LuaIndexNode With {.Target = Expression, .Key = New LuaConstNode With {.Value = Name, .Line = Expression.Line}, .Line = Expression.Line}
            ElseIf Match("symbol", "[") Then
                Dim Key As LuaNode = ParseExpression()
                Expect("symbol", "]")
                Expression = New LuaIndexNode With {.Target = Expression, .Key = Key, .Line = Expression.Line}
            ElseIf Match("symbol", ":") Then
                Dim Method As String = ExpectName()
                Dim Args As List(Of LuaNode) = ParseCallArguments()
                Expression = New LuaMethodCallNode With {.Target = Expression, .Method = Method, .Args = Args, .Line = Expression.Line}
            ElseIf Check("symbol", "(") OrElse Check("symbol", "{") OrElse Current.Kind = "string" Then
                Dim Args As List(Of LuaNode) = ParseCallArguments()
                Expression = New LuaCallNode With {.Target = Expression, .Args = Args, .Line = Expression.Line}
            Else
                Exit Do
            End If
        Loop
        Return Expression
    End Function

    Private Function ParseCallArguments() As List(Of LuaNode)
        If Current.Kind = "string" Then
            Dim Text As String = Current.Text
            Dim Line As Integer = Current.Line
            Advance()
            Return New List(Of LuaNode) From {New LuaConstNode With {.Value = Text, .Line = Line}}
        End If
        If Check("symbol", "{") Then
            Return New List(Of LuaNode) From {ParseTableConstructor()}
        End If
        Expect("symbol", "(")
        Dim Args As List(Of LuaNode) = ParseExprList()
        Expect("symbol", ")")
        Return Args
    End Function

End Class

Public Class LuaInterpreter

    Public ReadOnly Globals As New LuaScope()
    Private ReadOnly Random As New Random()

    '资源用量。每次由外部进入脚本时重置，脚本内部的相互调用不重置。
    Private CallDepth As Integer = 0
    Private Steps As Long = 0
    Private EvalDepth As Integer = 0

    Public Sub New()
        LuaStandardLibrary.Install(Me)
    End Sub

    ''' <summary>
    ''' 重置递归深度与步数统计。每次从启动器调用脚本前都需要调用。
    ''' </summary>
    Public Sub ResetExecutionState()
        CallDepth = 0
        Steps = 0
        EvalDepth = 0
    End Sub

    ''' <summary>
    ''' 记录一步执行。在每条语句与每轮循环中调用，用于终止死循环。
    ''' </summary>
    Private Sub Tick()
        Steps += 1
        If Steps > LuaLimits.MaxSteps Then
            Throw New LuaRuntimeException("脚本执行步数超过上限（" & LuaLimits.MaxSteps & "），可能存在死循环")
        End If
    End Sub

    ''' <summary>
    ''' 检查字符串长度，避免脚本通过拼接或重复生成超长字符串耗尽内存。
    ''' </summary>
    Friend Sub CheckStringLength(Length As Long)
        If Length > LuaLimits.MaxStringLength Then
            Throw New LuaRuntimeException("字符串长度超过上限（" & LuaLimits.MaxStringLength & " 字符）")
        End If
    End Sub

    Public Function Execute(Chunk As List(Of LuaNode), Scope As LuaScope) As Object
        Try
            ExecuteBlock(Chunk, Scope)
        Catch Ex As LuaReturnException
            Return Ex.Value
        End Try
        Return Nothing
    End Function

    Public Function ExecuteSource(Source As String, Optional Scope As LuaScope = Nothing) As Object
        '从外部进入脚本时重置资源用量，避免多次执行累计步数导致误判超限
        ResetExecutionState()
        Dim Tokens As List(Of LuaToken) = New LuaLexer(Source).Tokenize()
        Dim Chunk As List(Of LuaNode) = New LuaParser(Tokens).ParseChunk()
        Return Execute(Chunk, If(Scope, Globals))
    End Function

    Public Sub ExecuteBlock(Block As List(Of LuaNode), Scope As LuaScope)
        For Each Node As LuaNode In Block
            ExecuteStatement(Node, Scope)
        Next
    End Sub

    Private Sub ExecuteStatement(Node As LuaNode, Scope As LuaScope)
        Tick()
        Dim ConstNode As LuaConstNode = TryCast(Node, LuaConstNode)
        If TypeOf Node Is LuaLocalStmt Then
            Dim Stmt As LuaLocalStmt = DirectCast(Node, LuaLocalStmt)
            Dim Values As List(Of Object) = EvaluateList(Stmt.Values, Scope)
            For i As Integer = 0 To Stmt.Names.Count - 1
                Scope.Define(Stmt.Names(i), If(i < Values.Count, Values(i), Nothing))
            Next
            Return
        End If
        If TypeOf Node Is LuaAssignStmt Then
            Dim Stmt As LuaAssignStmt = DirectCast(Node, LuaAssignStmt)
            Dim Values As List(Of Object) = EvaluateList(Stmt.Values, Scope)
            For i As Integer = 0 To Stmt.Targets.Count - 1
                AssignTarget(Stmt.Targets(i), If(i < Values.Count, Values(i), Nothing), Scope)
            Next
            Return
        End If
        If TypeOf Node Is LuaCallStmt Then
            Evaluate(DirectCast(Node, LuaCallStmt).CallExpr, Scope)
            Return
        End If
        If TypeOf Node Is LuaIfStmt Then
            Dim Stmt As LuaIfStmt = DirectCast(Node, LuaIfStmt)
            For Each Branch As LuaIfBranch In Stmt.Branches
                If LuaUtils.Truthy(Evaluate(Branch.Condition, Scope)) Then
                    ExecuteBlock(Branch.Body, New LuaScope(Scope))
                    Return
                End If
            Next
            If Stmt.ElseBody.Count > 0 Then ExecuteBlock(Stmt.ElseBody, New LuaScope(Scope))
            Return
        End If
        If TypeOf Node Is LuaWhileStmt Then
            Dim Stmt As LuaWhileStmt = DirectCast(Node, LuaWhileStmt)
            Do While LuaUtils.Truthy(Evaluate(Stmt.Condition, Scope))
                Tick()
                Try
                    ExecuteBlock(Stmt.Body, New LuaScope(Scope))
                Catch Ex As LuaBreakException
                    Exit Do
                End Try
            Loop
            Return
        End If
        If TypeOf Node Is LuaRepeatStmt Then
            Dim Stmt As LuaRepeatStmt = DirectCast(Node, LuaRepeatStmt)
            Do
                Tick()
                Dim Inner As New LuaScope(Scope)
                Try
                    ExecuteBlock(Stmt.Body, Inner)
                Catch Ex As LuaBreakException
                    Exit Do
                End Try
                If LuaUtils.Truthy(Evaluate(Stmt.Condition, Inner)) Then Exit Do
            Loop
            Return
        End If
        If TypeOf Node Is LuaForNumStmt Then
            Dim Stmt As LuaForNumStmt = DirectCast(Node, LuaForNumStmt)
            Dim StartValue As Double = LuaUtils.ToNumber(Evaluate(Stmt.StartExpr, Scope))
            Dim LimitValue As Double = LuaUtils.ToNumber(Evaluate(Stmt.LimitExpr, Scope))
            Dim StepValue As Double = If(Stmt.StepExpr Is Nothing, 1.0, LuaUtils.ToNumber(Evaluate(Stmt.StepExpr, Scope)))
            If StepValue = 0 Then Throw New LuaRuntimeException("第 " & Stmt.Line & " 行：for 步长不能为 0")
            Dim Counter As Double = StartValue
            Do
                Tick()
                If StepValue > 0 Then
                    If Counter > LimitValue Then Exit Do
                Else
                    If Counter < LimitValue Then Exit Do
                End If
                Dim Inner As New LuaScope(Scope)
                Inner.Define(Stmt.Name, Counter)
                Try
                    ExecuteBlock(Stmt.Body, Inner)
                Catch Ex As LuaBreakException
                    Exit Do
                End Try
                Counter += StepValue
            Loop
            Return
        End If
        If TypeOf Node Is LuaForInStmt Then
            Dim Stmt As LuaForInStmt = DirectCast(Node, LuaForInStmt)
            Dim Values As List(Of Object) = EvaluateList(Stmt.Exprs, Scope)
            Dim Iterator As Object = If(Values.Count > 0, Values(0), Nothing)
            Dim State As Object = If(Values.Count > 1, Values(1), Nothing)
            Dim Control As Object = If(Values.Count > 2, Values(2), Nothing)
            Do
                Tick()
                Dim Result As LuaTuple = Invoke(Iterator, New Object() {State, Control}, Stmt.Line)
                Dim First As Object = If(Result.Values.Length > 0, Result.Values(0), Nothing)
                If First Is Nothing Then Exit Do
                Control = First
                Dim Inner As New LuaScope(Scope)
                For i As Integer = 0 To Stmt.Names.Count - 1
                    Inner.Define(Stmt.Names(i), If(i < Result.Values.Length, Result.Values(i), Nothing))
                Next
                Try
                    ExecuteBlock(Stmt.Body, Inner)
                Catch Ex As LuaBreakException
                    Exit Do
                End Try
            Loop
            Return
        End If
        If TypeOf Node Is LuaDoStmt Then
            ExecuteBlock(DirectCast(Node, LuaDoStmt).Body, New LuaScope(Scope))
            Return
        End If
        If TypeOf Node Is LuaReturnStmt Then
            Dim Stmt As LuaReturnStmt = DirectCast(Node, LuaReturnStmt)
            Throw New LuaReturnException(New LuaTuple(EvaluateList(Stmt.Values, Scope).ToArray()))
        End If
        If TypeOf Node Is LuaBreakStmt Then Throw New LuaBreakException()
        If TypeOf Node Is LuaFunctionStmt Then
            Dim Stmt As LuaFunctionStmt = DirectCast(Node, LuaFunctionStmt)
            Dim Closure As LuaClosure = CreateClosure(Stmt.Func, Scope)
            If Stmt.IsMethod Then Closure.Params.Insert(0, "self")
            AssignTarget(Stmt.Target, Closure, Scope)
            Return
        End If
        If TypeOf Node Is LuaLocalFunctionStmt Then
            Dim Stmt As LuaLocalFunctionStmt = DirectCast(Node, LuaLocalFunctionStmt)
            Scope.Define(Stmt.Name, Nothing)
            Scope.Define(Stmt.Name, CreateClosure(Stmt.Func, Scope))
        End If
    End Sub

    Private Sub AssignTarget(Target As LuaNode, Value As Object, Scope As LuaScope)
        Dim VarNode As LuaVarNode = TryCast(Target, LuaVarNode)
        If VarNode IsNot Nothing Then
            Scope.SetValue(VarNode.Name, Value)
            Return
        End If
        Dim IndexNode As LuaIndexNode = TryCast(Target, LuaIndexNode)
        If IndexNode Is Nothing Then Throw New LuaRuntimeException("无法赋值给该表达式")
        Dim TableValue As Object = Evaluate(IndexNode.Target, Scope)
        Dim KeyValue As Object = Evaluate(IndexNode.Key, Scope)
        SetIndex(TableValue, KeyValue, Value)
    End Sub

    Public Sub SetIndex(Target As Object, Key As Object, Value As Object)
        Dim Table As LuaTable = TryCast(Target, LuaTable)
        If Table IsNot Nothing Then
            If Table.GetValue(Key) Is Nothing AndAlso Table.Metatable IsNot Nothing Then
                Dim Handler As Object = Table.Metatable.GetValue("__newindex")
                Dim HandlerTable As LuaTable = TryCast(Handler, LuaTable)
                If HandlerTable IsNot Nothing Then
                    SetIndex(HandlerTable, Key, Value)
                    Return
                End If
                If Handler IsNot Nothing Then
                    Invoke(Handler, New Object() {Table, Key, Value}, 0)
                    Return
                End If
            End If
            Table.SetValue(Key, Value)
            Return
        End If
        Throw New LuaRuntimeException("尝试对非 table 值设置字段：" & LuaUtils.ToDisplayString(Target))
    End Sub

    Public Function CreateClosure(Func As LuaFunctionNode, Scope As LuaScope) As LuaClosure
        Return New LuaClosure(New List(Of String)(Func.Params), Func.HasVararg, Func.Body, Scope)
    End Function

    Public Function EvaluateList(Exprs As List(Of LuaNode), Scope As LuaScope) As List(Of Object)
        Dim Result As New List(Of Object)
        For i As Integer = 0 To Exprs.Count - 1
            If i = Exprs.Count - 1 Then
                Result.AddRange(EvaluateMulti(Exprs(i), Scope))
            Else
                Result.Add(Evaluate(Exprs(i), Scope))
            End If
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 按多值语义求值：函数调用与变长参数会展开为多个结果，其余表达式只产生一个值。
    ''' </summary>
    Public Function EvaluateMulti(Expr As LuaNode, Scope As LuaScope) As List(Of Object)
        Dim CallNode As LuaCallNode = TryCast(Expr, LuaCallNode)
        If CallNode IsNot Nothing Then
            Dim TargetValue As Object = Evaluate(CallNode.Target, Scope)
            Dim Args As List(Of Object) = EvaluateList(CallNode.Args, Scope)
            Return New List(Of Object)(Invoke(TargetValue, Args.ToArray(), CallNode.Line).Values)
        End If
        Dim MethodNode As LuaMethodCallNode = TryCast(Expr, LuaMethodCallNode)
        If MethodNode IsNot Nothing Then
            Dim TargetValue As Object = Evaluate(MethodNode.Target, Scope)
            Dim Args As List(Of Object) = EvaluateList(MethodNode.Args, Scope)
            Dim Bound As New List(Of Object) From {TargetValue}
            Bound.AddRange(Args)
            Return New List(Of Object)(Invoke(GetIndex(TargetValue, MethodNode.Method), Bound.ToArray(), MethodNode.Line).Values)
        End If
        If TypeOf Expr Is LuaVarargNode Then Return New List(Of Object)(Scope.FindVarargs())
        Return New List(Of Object) From {Evaluate(Expr, Scope)}
    End Function

    ''' <summary>
    ''' 只取表达式的第一个值，用于函数调用出现在单值上下文时的场景。
    ''' </summary>
    Private Function FirstValue(Value As Object) As Object
        Dim Tuple As LuaTuple = TryCast(Value, LuaTuple)
        If Tuple Is Nothing Then Return Value
        If Tuple.Values.Length = 0 Then Return Nothing
        Return Tuple.Values(0)
    End Function

    Public Function Evaluate(Expr As LuaNode, Scope As LuaScope) As Object
        If Expr Is Nothing Then Return Nothing
        '长表达式会形成很深的语法树，这里限制求值递归层级，避免 StackOverflow 直接结束进程
        EvalDepth += 1
        If EvalDepth > LuaLimits.MaxEvalDepth Then
            EvalDepth -= 1
            Throw New LuaRuntimeException("表达式嵌套层级超过上限（" & LuaLimits.MaxEvalDepth & "），表达式可能过长")
        End If
        Try
            Return EvaluateCore(Expr, Scope)
        Finally
            EvalDepth -= 1
        End Try
    End Function

    Private Function EvaluateCore(Expr As LuaNode, Scope As LuaScope) As Object
        Dim ConstNode As LuaConstNode = TryCast(Expr, LuaConstNode)
        If ConstNode IsNot Nothing Then Return ConstNode.Value
        If TypeOf Expr Is LuaNilNode Then Return Nothing
        Dim ParenNode As LuaParenNode = TryCast(Expr, LuaParenNode)
        If ParenNode IsNot Nothing Then Return Evaluate(ParenNode.Inner, Scope)
        Dim VarNode As LuaVarNode = TryCast(Expr, LuaVarNode)
        If VarNode IsNot Nothing Then Return Scope.GetValue(VarNode.Name)
        If TypeOf Expr Is LuaVarargNode Then
            Dim Args As Object() = Scope.FindVarargs()
            If Args.Length = 0 Then Return Nothing
            Return Args(0)
        End If
        Dim IndexNode As LuaIndexNode = TryCast(Expr, LuaIndexNode)
        If IndexNode IsNot Nothing Then
            Return GetIndex(Evaluate(IndexNode.Target, Scope), Evaluate(IndexNode.Key, Scope))
        End If
        Dim CallNode As LuaCallNode = TryCast(Expr, LuaCallNode)
        If CallNode IsNot Nothing Then
            Dim TargetValue As Object = Evaluate(CallNode.Target, Scope)
            Dim Args As List(Of Object) = EvaluateList(CallNode.Args, Scope)
            Return FirstValue(Invoke(TargetValue, Args.ToArray(), CallNode.Line))
        End If
        Dim MethodNode As LuaMethodCallNode = TryCast(Expr, LuaMethodCallNode)
        If MethodNode IsNot Nothing Then
            Dim TargetValue As Object = Evaluate(MethodNode.Target, Scope)
            Dim Args As List(Of Object) = EvaluateList(MethodNode.Args, Scope)
            Dim Bound As New List(Of Object) From {TargetValue}
            Bound.AddRange(Args)
            Return FirstValue(Invoke(GetIndex(TargetValue, MethodNode.Method), Bound.ToArray(), MethodNode.Line))
        End If
        Dim UnaryNode As LuaUnaryNode = TryCast(Expr, LuaUnaryNode)
        If UnaryNode IsNot Nothing Then
            Dim Operand As Object = Evaluate(UnaryNode.Operand, Scope)
            Select Case UnaryNode.Op
                Case "not"
                    Return Not LuaUtils.Truthy(Operand)
                Case "-"
                    Return -LuaUtils.ToNumber(Operand)
                Case "#"
                    Dim Table As LuaTable = TryCast(Operand, LuaTable)
                    If Table IsNot Nothing Then Return CDbl(Table.Length)
                    If TypeOf Operand Is String Then Return CDbl(DirectCast(Operand, String).Length)
                    Throw New LuaRuntimeException("第 " & UnaryNode.Line & " 行：# 只能用于 table 或字符串")
            End Select
        End If
        Dim BinaryNode As LuaBinaryNode = TryCast(Expr, LuaBinaryNode)
        If BinaryNode IsNot Nothing Then Return EvaluateBinary(BinaryNode, Scope)
        Dim TableNode As LuaTableNode = TryCast(Expr, LuaTableNode)
        If TableNode IsNot Nothing Then
            Dim Result As New LuaTable()
            Dim ArrayIndex As Integer = 1
            For i As Integer = 0 To TableNode.Fields.Count - 1
                Dim Field As LuaTableField = TableNode.Fields(i)
                If Field.Key IsNot Nothing Then
                    Result.SetValue(Evaluate(Field.Key, Scope), Evaluate(Field.Value, Scope))
                Else
                    If i = TableNode.Fields.Count - 1 Then
                        For Each Item As Object In EvaluateMulti(Field.Value, Scope)
                            Result.SetValue(CDbl(ArrayIndex), Item)
                            ArrayIndex += 1
                        Next
                    Else
                        Result.SetValue(CDbl(ArrayIndex), Evaluate(Field.Value, Scope))
                        ArrayIndex += 1
                    End If
                End If
            Next
            Return Result
        End If
        Dim FuncNode As LuaFunctionNode = TryCast(Expr, LuaFunctionNode)
        If FuncNode IsNot Nothing Then Return CreateClosure(FuncNode, Scope)
        Throw New LuaRuntimeException("无法计算的表达式")
    End Function

    Public Function GetIndex(Target As Object, Key As Object) As Object
        Dim Table As LuaTable = TryCast(Target, LuaTable)
        If Table IsNot Nothing Then
            Dim Value As Object = Table.GetValue(Key)
            If Value IsNot Nothing OrElse Table.Metatable Is Nothing Then Return Value
            Dim Handler As Object = Table.Metatable.GetValue("__index")
            If Handler Is Nothing Then Return Nothing
            Dim HandlerTable As LuaTable = TryCast(Handler, LuaTable)
            If HandlerTable IsNot Nothing Then Return GetIndex(HandlerTable, Key)
            Return FirstValue(Invoke(Handler, New Object() {Table, Key}, 0))
        End If
        If TypeOf Target Is String Then
            Dim Library As LuaTable = TryCast(Globals.GetValue("string"), LuaTable)
            If Library IsNot Nothing Then Return Library.GetValue(Key)
        End If
        Throw New LuaRuntimeException("尝试索引非 table 值：" & LuaUtils.ToDisplayString(Target))
    End Function

    Public Function Invoke(Target As Object, Args As Object(), Line As Integer) As LuaTuple
        Dim Closure As LuaClosure = TryCast(Target, LuaClosure)
        If Closure IsNot Nothing Then Return CallClosure(Closure, Args, Line)
        Dim Native As LuaNativeFunction = TryCast(Target, LuaNativeFunction)
        If Native IsNot Nothing Then Return LuaUtils.Pack(Native.Handler(Me, Args))
        Throw New LuaRuntimeException("第 " & Line & " 行：尝试调用非函数值 " & LuaUtils.ToDisplayString(Target))
    End Function

    Public Function CallClosure(Closure As LuaClosure, Args As Object(), Optional Line As Integer = 0) As LuaTuple
        CallDepth += 1
        If CallDepth > LuaLimits.MaxCallDepth Then
            CallDepth -= 1
            Throw New LuaRuntimeException("第 " & Line & " 行：函数调用层级超过上限（" & LuaLimits.MaxCallDepth & "），可能存在无限递归")
        End If
        Try
            Dim Scope As New LuaScope(Closure.Scope)
            For i As Integer = 0 To Closure.Params.Count - 1
                Scope.Define(Closure.Params(i), If(i < Args.Length, Args(i), Nothing))
            Next
            If Closure.HasVararg Then
                Dim Extra As New List(Of Object)
                For i As Integer = Closure.Params.Count To Args.Length - 1
                    Extra.Add(Args(i))
                Next
                Scope.Varargs = Extra.ToArray()
            End If
            Try
                ExecuteBlock(Closure.Body, Scope)
            Catch Ex As LuaReturnException
                Return LuaUtils.Pack(Ex.Value)
            End Try
            Return New LuaTuple(New Object() {})
        Finally
            CallDepth -= 1
        End Try
    End Function

    Private Function EvaluateBinary(Node As LuaBinaryNode, Scope As LuaScope) As Object
        If Node.Op = "and" Then
            Dim LeftValue As Object = Evaluate(Node.Left, Scope)
            If Not LuaUtils.Truthy(LeftValue) Then Return LeftValue
            Return Evaluate(Node.Right, Scope)
        End If
        If Node.Op = "or" Then
            Dim LeftValue As Object = Evaluate(Node.Left, Scope)
            If LuaUtils.Truthy(LeftValue) Then Return LeftValue
            Return Evaluate(Node.Right, Scope)
        End If
        Dim Left As Object = Evaluate(Node.Left, Scope)
        Dim Right As Object = Evaluate(Node.Right, Scope)
        Select Case Node.Op
            Case ".."
                Dim LeftText As String = ToConcatString(Left)
                Dim RightText As String = ToConcatString(Right)
                CheckStringLength(CLng(LeftText.Length) + RightText.Length)
                Return LeftText & RightText
            Case "=="
                Return LuaEquals(Left, Right)
            Case "~="
                Return Not LuaEquals(Left, Right)
            Case "<", ">", "<=", ">="
                Return CompareValues(Node.Op, Left, Right, Node.Line)
            Case "+"
                Return LuaUtils.ToNumber(Left) + LuaUtils.ToNumber(Right)
            Case "-"
                Return LuaUtils.ToNumber(Left) - LuaUtils.ToNumber(Right)
            Case "*"
                Return LuaUtils.ToNumber(Left) * LuaUtils.ToNumber(Right)
            Case "/"
                Return LuaUtils.ToNumber(Left) / LuaUtils.ToNumber(Right)
            Case "%"
                Dim A As Double = LuaUtils.ToNumber(Left)
                Dim B As Double = LuaUtils.ToNumber(Right)
                Return A - Math.Floor(A / B) * B
            Case "^"
                Return Math.Pow(LuaUtils.ToNumber(Left), LuaUtils.ToNumber(Right))
        End Select
        Throw New LuaRuntimeException("第 " & Node.Line & " 行：不支持的运算符 " & Node.Op)
    End Function

    Private Function ToConcatString(Value As Object) As String
        If Value Is Nothing Then Throw New LuaRuntimeException("尝试拼接 nil")
        If TypeOf Value Is String Then Return DirectCast(Value, String)
        If LuaUtils.IsNumber(Value) Then Return LuaUtils.ToDisplayString(Value)
        Throw New LuaRuntimeException("尝试拼接非字符串值：" & LuaUtils.ToDisplayString(Value))
    End Function

    Private Function LuaEquals(Left As Object, Right As Object) As Boolean
        If Left Is Nothing AndAlso Right Is Nothing Then Return True
        If Left Is Nothing OrElse Right Is Nothing Then Return False
        If LuaUtils.IsNumber(Left) AndAlso LuaUtils.IsNumber(Right) Then Return LuaUtils.ToNumber(Left) = LuaUtils.ToNumber(Right)
        If TypeOf Left Is String AndAlso TypeOf Right Is String Then Return String.Equals(DirectCast(Left, String), DirectCast(Right, String), StringComparison.Ordinal)
        If TypeOf Left Is Boolean AndAlso TypeOf Right Is Boolean Then Return DirectCast(Left, Boolean) = DirectCast(Right, Boolean)
        Return ReferenceEquals(Left, Right)
    End Function

    Private Function CompareValues(Op As String, Left As Object, Right As Object, Line As Integer) As Boolean
        If LuaUtils.IsNumber(Left) AndAlso LuaUtils.IsNumber(Right) Then
            Dim A As Double = LuaUtils.ToNumber(Left)
            Dim B As Double = LuaUtils.ToNumber(Right)
            Select Case Op
                Case "<" : Return A < B
                Case ">" : Return A > B
                Case "<=" : Return A <= B
                Case ">=" : Return A >= B
            End Select
        End If
        If TypeOf Left Is String AndAlso TypeOf Right Is String Then
            Dim Compare As Integer = String.CompareOrdinal(DirectCast(Left, String), DirectCast(Right, String))
            Select Case Op
                Case "<" : Return Compare < 0
                Case ">" : Return Compare > 0
                Case "<=" : Return Compare <= 0
                Case ">=" : Return Compare >= 0
            End Select
        End If
        Throw New LuaRuntimeException("第 " & Line & " 行：无法比较 " & LuaUtils.ToDisplayString(Left) & " 与 " & LuaUtils.ToDisplayString(Right))
    End Function

End Class

Public Module LuaStandardLibrary

    Public Sub Install(Interp As LuaInterpreter)
        Register(Interp, "print", AddressOf StdPrint)
        Register(Interp, "type", AddressOf StdType)
        Register(Interp, "tostring", AddressOf StdToString)
        Register(Interp, "tonumber", AddressOf StdToNumber)
        Register(Interp, "pairs", AddressOf StdPairs)
        Register(Interp, "ipairs", AddressOf StdIpairs)
        Register(Interp, "next", AddressOf StdNext)
        Register(Interp, "select", AddressOf StdSelect)
        Register(Interp, "unpack", AddressOf StdUnpack)
        Register(Interp, "error", AddressOf StdError)
        Register(Interp, "assert", AddressOf StdAssert)
        Register(Interp, "pcall", AddressOf StdPcall)
        Register(Interp, "rawget", AddressOf StdRawGet)
        Register(Interp, "rawset", AddressOf StdRawSet)
        Register(Interp, "setmetatable", AddressOf StdSetMetatable)
        Register(Interp, "getmetatable", AddressOf StdGetMetatable)
        Register(Interp, "rawequal", AddressOf StdRawEqual)
        Register(Interp, "require", AddressOf StdRequire)
        RegisterLibrary(Interp, "table", AddressOf InstallTable)
        RegisterLibrary(Interp, "string", AddressOf InstallString)
        RegisterLibrary(Interp, "math", AddressOf InstallMath)
        RegisterLibrary(Interp, "os", AddressOf InstallOs)
    End Sub

    Private Sub Register(Interp As LuaInterpreter, Name As String, Handler As Func(Of LuaInterpreter, Object(), Object))
        Interp.Globals.Define(Name, New LuaNativeFunction(Name, Handler))
    End Sub

    Private Sub RegisterLibrary(Interp As LuaInterpreter, Name As String, Installer As Action(Of LuaInterpreter, LuaTable))
        Dim Library As New LuaTable()
        Installer(Interp, Library)
        Interp.Globals.Define(Name, Library)
    End Sub

    Private Function Arg(Args As Object(), Index As Integer) As Object
        If Index < Args.Length Then Return Args(Index)
        Return Nothing
    End Function

    Private Function ArgText(Args As Object(), Index As Integer) As String
        Return LuaUtils.ToDisplayString(Arg(Args, Index))
    End Function

    Private Function ArgNumber(Args As Object(), Index As Integer) As Double
        Return LuaUtils.ToNumber(Arg(Args, Index))
    End Function

    Private Function ArgTable(Args As Object(), Index As Integer) As LuaTable
        Dim Table As LuaTable = TryCast(Arg(Args, Index), LuaTable)
        If Table Is Nothing Then Throw New LuaRuntimeException("参数 " & Index & " 必须是 table")
        Return Table
    End Function

    Private Function StdPrint(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Parts As New List(Of String)
        For Each Item As Object In Args
            Parts.Add(LuaUtils.ToDisplayString(Item))
        Next
        Diagnostics.Debug.WriteLine(String.Join(ChrW(9), Parts))
        Return Nothing
    End Function

    Private Function StdType(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Value As Object = Arg(Args, 0)
        If Value Is Nothing Then Return "nil"
        If TypeOf Value Is Boolean Then Return "boolean"
        If LuaUtils.IsNumber(Value) Then Return "number"
        If TypeOf Value Is String Then Return "string"
        If TypeOf Value Is LuaTable Then Return "table"
        If TypeOf Value Is LuaClosure OrElse TypeOf Value Is LuaNativeFunction Then Return "function"
        Return "userdata"
    End Function

    Private Function StdToString(Interp As LuaInterpreter, Args As Object()) As Object
        Return LuaUtils.ToDisplayString(Arg(Args, 0))
    End Function

    Private Function StdToNumber(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Value As Object = Arg(Args, 0)
        If Value Is Nothing Then Return Nothing
        If LuaUtils.IsNumber(Value) Then Return LuaUtils.ToNumber(Value)
        If TypeOf Value Is String Then
            Dim Text As String = DirectCast(Value, String).Trim()
            Dim Base As Object = Arg(Args, 1)
            If Base IsNot Nothing Then
                Dim Radix As Integer = CInt(LuaUtils.ToNumber(Base))
                Dim Parsed As Long = 0
                If Long.TryParse(Text, NumberStyles.Integer, CultureInfo.InvariantCulture, Parsed) Then Return CDbl(Parsed)
                Return Nothing
            End If
            Dim Number As Double = 0
            If Double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, Number) Then Return Number
        End If
        Return Nothing
    End Function

    Private Function StdPairs(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim Keys As New List(Of Object)(Table.Items.Keys)
        Dim Position As Integer = 0
        Dim Iter As Func(Of LuaInterpreter, Object(), Object) = Function(I As LuaInterpreter, A As Object()) As Object
                                                                    If Position >= Keys.Count Then Return Nothing
                                                                    Dim Key As Object = Keys(Position)
                                                                    Position += 1
                                                                    Return New LuaTuple(New Object() {Key, Table.GetValue(Key)})
                                                                End Function
        Return New LuaTuple(New Object() {New LuaNativeFunction("next", Iter), Table, Nothing})
    End Function

    Private Function StdIpairs(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim Iter As Func(Of LuaInterpreter, Object(), Object) = Function(I As LuaInterpreter, A As Object()) As Object
                                                                    Dim Index As Integer = 0
                                                                    If A.Length > 1 AndAlso LuaUtils.IsNumber(A(1)) Then Index = CInt(LuaUtils.ToNumber(A(1)))
                                                                    Dim NextIndex As Integer = Index + 1
                                                                    Dim Value As Object = Table.GetValue(CDbl(NextIndex))
                                                                    If Value Is Nothing Then Return Nothing
                                                                    Return New LuaTuple(New Object() {CDbl(NextIndex), Value})
                                                                End Function
        Return New LuaTuple(New Object() {New LuaNativeFunction("ipairs", Iter), Table, 0})
    End Function

    Private Function StdNext(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim Control As Object = Arg(Args, 1)
        Dim Keys As New List(Of Object)(Table.Items.Keys)
        Dim Start As Integer = 0
        If Control IsNot Nothing Then
            Dim Index As Integer = Keys.IndexOf(LuaUtils.NormalizeKey(Control))
            If Index >= 0 Then Start = Index + 1
        End If
        If Start >= Keys.Count Then Return Nothing
        Dim Key As Object = Keys(Start)
        Return New LuaTuple(New Object() {Key, Table.GetValue(Key)})
    End Function

    Private Function StdSelect(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Index As Object = Arg(Args, 0)
        If TypeOf Index Is String AndAlso DirectCast(Index, String) = "#" Then Return CDbl(Math.Max(Args.Length - 1, 0))
        Dim Start As Integer = CInt(LuaUtils.ToNumber(Index))
        If Start < 0 Then Start = Args.Length + Start
        Dim Values As New List(Of Object)
        For i As Integer = Start To Args.Length - 1
            Values.Add(Args(i))
        Next
        Return New LuaTuple(Values.ToArray())
    End Function

    Private Function StdUnpack(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim FromIndex As Integer = If(Arg(Args, 1) Is Nothing, 1, CInt(ArgNumber(Args, 1)))
        Dim ToIndex As Integer = If(Arg(Args, 2) Is Nothing, Table.Length, CInt(ArgNumber(Args, 2)))
        Dim Values As New List(Of Object)
        For i As Integer = FromIndex To ToIndex
            Values.Add(Table.GetValue(CDbl(i)))
        Next
        Return New LuaTuple(Values.ToArray())
    End Function

    Private Function StdError(Interp As LuaInterpreter, Args As Object()) As Object
        Throw New LuaRuntimeException(ArgText(Args, 0))
    End Function

    Private Function StdAssert(Interp As LuaInterpreter, Args As Object()) As Object
        If Not LuaUtils.Truthy(Arg(Args, 0)) Then Throw New LuaRuntimeException(If(Arg(Args, 1) Is Nothing, "assert 失败", ArgText(Args, 1)))
        Return New LuaTuple(Args)
    End Function

    Private Function StdPcall(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Target As Object = Arg(Args, 0)
        Dim CallArgs As New List(Of Object)
        For i As Integer = 1 To Args.Length - 1
            CallArgs.Add(Args(i))
        Next
        Try
            Dim Result As LuaTuple = Interp.Invoke(Target, CallArgs.ToArray(), 0)
            Dim Values As New List(Of Object) From {True}
            Values.AddRange(Result.Values)
            Return New LuaTuple(Values.ToArray())
        Catch Ex As Exception
            Return New LuaTuple(New Object() {False, Ex.Message})
        End Try
    End Function

    Private Function StdRawGet(Interp As LuaInterpreter, Args As Object()) As Object
        Return ArgTable(Args, 0).GetValue(Arg(Args, 1))
    End Function

    Private Function StdRawSet(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Table.SetValue(Arg(Args, 1), Arg(Args, 2))
        Return Table
    End Function

    Private Function StdSetMetatable(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim Meta As Object = Arg(Args, 1)
        If Meta Is Nothing Then
            Table.Metatable = Nothing
            Return Table
        End If
        Dim MetaTable As LuaTable = TryCast(Meta, LuaTable)
        If MetaTable Is Nothing Then Throw New LuaRuntimeException("setmetatable 的第二个参数必须是 table 或 nil")
        Table.Metatable = MetaTable
        Return Table
    End Function

    Private Function StdGetMetatable(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = TryCast(Arg(Args, 0), LuaTable)
        If Table Is Nothing Then Return Nothing
        Return Table.Metatable
    End Function

    Private Function StdRawEqual(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Left As Object = Arg(Args, 0)
        Dim Right As Object = Arg(Args, 1)
        If Left Is Nothing AndAlso Right Is Nothing Then Return True
        If Left Is Nothing OrElse Right Is Nothing Then Return False
        If LuaUtils.IsNumber(Left) AndAlso LuaUtils.IsNumber(Right) Then Return LuaUtils.ToNumber(Left) = LuaUtils.ToNumber(Right)
        If TypeOf Left Is String AndAlso TypeOf Right Is String Then Return String.Equals(DirectCast(Left, String), DirectCast(Right, String), StringComparison.Ordinal)
        Return ReferenceEquals(Left, Right)
    End Function

    Private Function StdRequire(Interp As LuaInterpreter, Args As Object()) As Object
        Throw New LuaRuntimeException("Lua 扩展不支持 require，请把所有代码写在同一个 .lua 文件中（请求模块：" & ArgText(Args, 0) & "）")
    End Function

    Private Sub AddLibraryFunction(Library As LuaTable, Name As String, Handler As Func(Of LuaInterpreter, Object(), Object))
        Library.SetValue(Name, New LuaNativeFunction(Name, Handler))
    End Sub

    Private Sub InstallTable(Interp As LuaInterpreter, Library As LuaTable)
        AddLibraryFunction(Library, "insert", AddressOf StdTableInsert)
        AddLibraryFunction(Library, "remove", AddressOf StdTableRemove)
        AddLibraryFunction(Library, "concat", AddressOf StdTableConcat)
        AddLibraryFunction(Library, "sort", AddressOf StdTableSort)
        AddLibraryFunction(Library, "unpack", AddressOf StdUnpack)
    End Sub

    Private Function StdTableSort(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim Comparator As Object = Arg(Args, 1)
        Dim Values As New List(Of Object)
        For i As Integer = 1 To Table.Length
            Values.Add(Table.GetValue(CDbl(i)))
        Next
        Dim Comparison As New Comparison(Of Object)(Function(Left As Object, Right As Object) As Integer
                                                        Dim Less As Boolean
                                                        If Comparator Is Nothing Then
                                                            Less = DefaultLess(Left, Right)
                                                            If Less Then Return -1
                                                            If DefaultLess(Right, Left) Then Return 1
                                                            Return 0
                                                        End If
                                                        Less = LuaUtils.Truthy(Interp.Invoke(Comparator, New Object() {Left, Right}, 0).Values(0))
                                                        If Less Then Return -1
                                                        If LuaUtils.Truthy(Interp.Invoke(Comparator, New Object() {Right, Left}, 0).Values(0)) Then Return 1
                                                        Return 0
                                                    End Function)
        Values.Sort(Comparison)
        For i As Integer = 0 To Values.Count - 1
            Table.SetValue(CDbl(i + 1), Values(i))
        Next
        Return Nothing
    End Function

    Private Function DefaultLess(Left As Object, Right As Object) As Boolean
        If LuaUtils.IsNumber(Left) AndAlso LuaUtils.IsNumber(Right) Then Return LuaUtils.ToNumber(Left) < LuaUtils.ToNumber(Right)
        If TypeOf Left Is String AndAlso TypeOf Right Is String Then Return String.CompareOrdinal(DirectCast(Left, String), DirectCast(Right, String)) < 0
        Throw New LuaRuntimeException("table.sort 无法比较 " & LuaUtils.ToDisplayString(Left) & " 与 " & LuaUtils.ToDisplayString(Right))
    End Function

    Private Function StdTableInsert(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        If Args.Length >= 3 Then
            Dim Position As Integer = CInt(ArgNumber(Args, 1))
            For i As Integer = Table.Length To Position Step -1
                Table.SetValue(CDbl(i + 1), Table.GetValue(CDbl(i)))
            Next
            Table.SetValue(CDbl(Position), Arg(Args, 2))
        Else
            Table.SetValue(CDbl(Table.Length + 1), Arg(Args, 1))
        End If
        Return Nothing
    End Function

    Private Function StdTableRemove(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim Position As Integer = If(Arg(Args, 1) Is Nothing, Table.Length, CInt(ArgNumber(Args, 1)))
        If Position < 1 OrElse Position > Table.Length Then Return Nothing
        Dim Removed As Object = Table.GetValue(CDbl(Position))
        For i As Integer = Position To Table.Length - 1
            Table.SetValue(CDbl(i), Table.GetValue(CDbl(i + 1)))
        Next
        Table.SetValue(CDbl(Table.Length), Nothing)
        Return Removed
    End Function

    Private Function StdTableConcat(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Table As LuaTable = ArgTable(Args, 0)
        Dim Separator As String = If(Arg(Args, 1) Is Nothing, "", ArgText(Args, 1))
        Dim FromIndex As Integer = If(Arg(Args, 2) Is Nothing, 1, CInt(ArgNumber(Args, 2)))
        Dim ToIndex As Integer = If(Arg(Args, 3) Is Nothing, Table.Length, CInt(ArgNumber(Args, 3)))
        Dim Parts As New List(Of String)
        Dim Total As Long = 0
        For i As Integer = FromIndex To ToIndex
            Dim Value As Object = Table.GetValue(CDbl(i))
            If Value Is Nothing Then Throw New LuaRuntimeException("table.concat 遇到 nil（索引 " & i & "）")
            Dim Text As String = LuaUtils.ToDisplayString(Value)
            Total += Text.Length + Separator.Length
            Interp.CheckStringLength(Total)
            Parts.Add(Text)
        Next
        Return String.Join(Separator, Parts)
    End Function

    Private Sub InstallString(Interp As LuaInterpreter, Library As LuaTable)
        AddLibraryFunction(Library, "len", AddressOf StdStringLen)
        AddLibraryFunction(Library, "sub", AddressOf StdStringSub)
        AddLibraryFunction(Library, "upper", AddressOf StdStringUpper)
        AddLibraryFunction(Library, "lower", AddressOf StdStringLower)
        AddLibraryFunction(Library, "rep", AddressOf StdStringRep)
        AddLibraryFunction(Library, "format", AddressOf StdStringFormat)
        AddLibraryFunction(Library, "find", AddressOf StdStringFind)
        AddLibraryFunction(Library, "match", AddressOf StdStringMatch)
        AddLibraryFunction(Library, "gmatch", AddressOf StdStringGmatch)
        AddLibraryFunction(Library, "gsub", AddressOf StdStringGsub)
        AddLibraryFunction(Library, "byte", AddressOf StdStringByte)
        AddLibraryFunction(Library, "char", AddressOf StdStringChar)
    End Sub

    Private Function StdStringLen(Interp As LuaInterpreter, Args As Object()) As Object
        Return CDbl(ArgText(Args, 0).Length)
    End Function

    Private Function NormalizeIndex(Index As Integer, Length As Integer) As Integer
        If Index < 0 Then Return Length + Index + 1
        Return Index
    End Function

    Private Function StdStringSub(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Text As String = ArgText(Args, 0)
        Dim FromIndex As Integer = NormalizeIndex(CInt(ArgNumber(Args, 1)), Text.Length)
        Dim ToIndex As Integer = If(Arg(Args, 2) Is Nothing, Text.Length, NormalizeIndex(CInt(ArgNumber(Args, 2)), Text.Length))
        If FromIndex < 1 Then FromIndex = 1
        If ToIndex > Text.Length Then ToIndex = Text.Length
        If FromIndex > ToIndex Then Return ""
        Return Text.Substring(FromIndex - 1, ToIndex - FromIndex + 1)
    End Function

    Private Function StdStringUpper(Interp As LuaInterpreter, Args As Object()) As Object
        Return ArgText(Args, 0).ToUpperInvariant()
    End Function

    Private Function StdStringLower(Interp As LuaInterpreter, Args As Object()) As Object
        Return ArgText(Args, 0).ToLowerInvariant()
    End Function

    Private Function StdStringRep(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Text As String = ArgText(Args, 0)
        Dim Count As Integer = CInt(ArgNumber(Args, 1))
        Dim Separator As String = If(Arg(Args, 2) Is Nothing, "", ArgText(Args, 2))
        If Count <= 0 Then Return ""
        Dim Total As Long = CLng(Text.Length) * Count + CLng(Separator.Length) * Math.Max(Count - 1, 0)
        Interp.CheckStringLength(Total)
        Dim Parts As New List(Of String)
        For i As Integer = 1 To Count
            Parts.Add(Text)
        Next
        Return String.Join(Separator, Parts)
    End Function

    Private Function StdStringFormat(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Format As String = ArgText(Args, 0)
        Dim Builder As New StringBuilder()
        Dim Placeholders As New List(Of String)
        Dim Position As Integer = 0
        Do While Position < Format.Length
            Dim C As Char = Format(Position)
            If C <> "%"c Then
                Builder.Append(C)
                Position += 1
                Continue Do
            End If
            If Position + 1 < Format.Length AndAlso Format(Position + 1) = "%"c Then
                Builder.Append("%"c)
                Position += 2
                Continue Do
            End If
            Dim Start As Integer = Position
            Position += 1
            Do While Position < Format.Length AndAlso "-+ #0".Contains(Format(Position))
                Position += 1
            Loop
            Do While Position < Format.Length AndAlso Char.IsDigit(Format(Position))
                Position += 1
            Loop
            If Position < Format.Length AndAlso Format(Position) = "."c Then
                Position += 1
                Do While Position < Format.Length AndAlso Char.IsDigit(Format(Position))
                    Position += 1
                Loop
            End If
            If Position >= Format.Length Then Exit Do
            Dim Spec As Char = Format(Position)
            Position += 1
            Dim Flags As String = Format.Substring(Start, Position - Start)
            Dim Precision As Integer = -1
            Dim DotIndex As Integer = Flags.IndexOf("."c)
            If DotIndex >= 0 Then
                Dim DigitText As String = Flags.Substring(DotIndex + 1, Flags.Length - DotIndex - 2)
                Dim ParsedPrecision As Integer = 0
                If Integer.TryParse(DigitText, ParsedPrecision) Then Precision = ParsedPrecision
            End If
            Select Case Char.ToLowerInvariant(Spec)
                Case "d"c, "i"c, "u"c, "o"c, "c"c
                    Placeholders.Add("{" & Placeholders.Count & ":F0}")
                Case "x"c
                    Placeholders.Add("{" & Placeholders.Count & ":X}")
                Case "f"c
                    Placeholders.Add("{" & Placeholders.Count & ":F" & Math.Max(Precision, 0) & "}")
                Case "e"c
                    Placeholders.Add("{" & Placeholders.Count & ":E" & Math.Max(Precision, 0) & "}")
                Case Else
                    Placeholders.Add("{" & Placeholders.Count & "}")
            End Select
            Builder.Append(Placeholders(Placeholders.Count - 1))
        Loop
        Dim Values As New List(Of Object)
        For i As Integer = 1 To Args.Length - 1
            Values.Add(Args(i))
        Next
        Dim ManagedFormat As String = Builder.ToString()
        Try
            Return String.Format(CultureInfo.InvariantCulture, ManagedFormat, Values.ToArray())
        Catch Ex As Exception
            Return ManagedFormat
        End Try
    End Function

    Private Function StdStringFind(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Text As String = ArgText(Args, 0)
        Dim Pattern As String = ArgText(Args, 1)
        Dim Start As Integer = If(Arg(Args, 2) Is Nothing, 1, CInt(ArgNumber(Args, 2)))
        If Start < 0 Then Start = Math.Max(Text.Length + Start + 1, 1)
        If Start < 1 Then Start = 1
        Dim Plain As Boolean = LuaUtils.Truthy(Arg(Args, 3))
        If Plain Then
            Dim Index As Integer = Text.IndexOf(Pattern, Start - 1, StringComparison.Ordinal)
            If Index < 0 Then Return Nothing
            Return New LuaTuple(New Object() {CDbl(Index + 1), CDbl(Index + Pattern.Length)})
        End If
        Dim Found As Match = Regex.Match(Text.Substring(Start - 1), LuaPatternToRegex(Pattern))
        If Not Found.Success Then Return Nothing
        Return New LuaTuple(New Object() {CDbl(Found.Index + Start), CDbl(Found.Index + Found.Length + Start - 1)})
    End Function

    Private Function StdStringMatch(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Text As String = ArgText(Args, 0)
        Dim Pattern As String = ArgText(Args, 1)
        Dim Start As Integer = If(Arg(Args, 2) Is Nothing, 1, CInt(ArgNumber(Args, 2)))
        If Start < 1 Then Start = 1
        If Start > Text.Length Then Return Nothing
        Dim Found As Match = Regex.Match(Text.Substring(Start - 1), LuaPatternToRegex(Pattern))
        If Not Found.Success Then Return Nothing
        If Found.Groups.Count > 1 Then
            Dim Values As New List(Of Object)
            For i As Integer = 1 To Found.Groups.Count - 1
                Values.Add(Found.Groups(i).Value)
            Next
            Return New LuaTuple(Values.ToArray())
        End If
        Return Found.Value
    End Function

    Private Function StdStringGmatch(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Text As String = ArgText(Args, 0)
        Dim Found As MatchCollection = Regex.Matches(Text, LuaPatternToRegex(ArgText(Args, 1)))
        Dim Position As Integer = 0
        Dim Iter As Func(Of LuaInterpreter, Object(), Object) = Function(I As LuaInterpreter, A As Object()) As Object
                                                                    If Position >= Found.Count Then Return Nothing
                                                                    Dim Current As Match = Found(Position)
                                                                    Position += 1
                                                                    If Current.Groups.Count > 1 Then
                                                                        Dim Values As New List(Of Object)
                                                                        For j As Integer = 1 To Current.Groups.Count - 1
                                                                            Values.Add(Current.Groups(j).Value)
                                                                        Next
                                                                        Return New LuaTuple(Values.ToArray())
                                                                    End If
                                                                    Return Current.Value
                                                                End Function
        Return New LuaNativeFunction("gmatch", Iter)
    End Function

    Private Function StdStringGsub(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Text As String = ArgText(Args, 0)
        Dim Pattern As String = ArgText(Args, 1)
        Dim Replacement As Object = Arg(Args, 2)
        Dim ReplacementText As String = TryCast(Replacement, String)
        Dim Count As Integer = 0
        Dim Result As String = Regex.Replace(Text, LuaPatternToRegex(Pattern), Function(M As Match) As String
                                                                  Count += 1
                                                                  If ReplacementText Is Nothing Then
                                                                      Dim CallArgs As New List(Of Object)
                                                                      For i As Integer = 0 To M.Groups.Count - 1
                                                                          CallArgs.Add(M.Groups(i).Value)
                                                                      Next
                                                                      Dim Returned As Object = Interp.Invoke(Replacement, CallArgs.ToArray(), 0).Values(0)
                                                                      If Returned Is Nothing Then Return M.Value
                                                                      Return LuaUtils.ToDisplayString(Returned)
                                                                  End If
                                                                  Dim Value As String = ReplacementText
                                                                  Value = Value.Replace("%0", M.Value)
                                                                  For i As Integer = 1 To M.Groups.Count - 1
                                                                      Value = Value.Replace("%" & i, M.Groups(i).Value)
                                                                  Next
                                                                  Value = Value.Replace("%%", "%"c)
                                                                  Return Value
                                                              End Function)
        Return New LuaTuple(New Object() {Result, CDbl(Count)})
    End Function

    ''' <summary>
    ''' 把 Lua 模式串翻译为 .NET 正则表达式，支持 %d、%a、%s、%w、-（非贪婪）、[...] 与转义。
    ''' </summary>
    Private Function LuaPatternToRegex(Pattern As String) As String
        Dim Builder As New StringBuilder()
        Dim Position As Integer = 0
        Do While Position < Pattern.Length
            Dim C As Char = Pattern(Position)
            If C = "%"c Then
                Position += 1
                If Position >= Pattern.Length Then
                    Builder.Append("\")
                    Exit Do
                End If
                Builder.Append(TranslatePatternClass(Pattern(Position), False))
            ElseIf C = "["c Then
                Dim EndPos As Integer = Position + 1
                If EndPos < Pattern.Length AndAlso Pattern(EndPos) = "^"c Then EndPos += 1
                If EndPos < Pattern.Length AndAlso Pattern(EndPos) = "]"c Then EndPos += 1
                Do While EndPos < Pattern.Length AndAlso Pattern(EndPos) <> "]"c
                    EndPos += 1
                Loop
                If EndPos >= Pattern.Length Then
                    Builder.Append("\")
                Else
                    Builder.Append("[")
                    Dim Inner As String = Pattern.Substring(Position + 1, EndPos - Position - 1)
                    Dim InnerPosition As Integer = 0
                    Do While InnerPosition < Inner.Length
                        Dim InnerChar As Char = Inner(InnerPosition)
                        If InnerChar = "%"c AndAlso InnerPosition + 1 < Inner.Length Then
                            Builder.Append(TranslatePatternClass(Inner(InnerPosition + 1), True))
                            InnerPosition += 2
                            Continue Do
                        End If
                        If InnerChar = "\"c OrElse InnerChar = "]"c Then Builder.Append("\")
                        Builder.Append(InnerChar)
                        InnerPosition += 1
                    Loop
                    Builder.Append("]")
                    Position = EndPos
                End If
            ElseIf C = "-"c AndAlso Position > 0 Then
                Builder.Append("*?")
            ElseIf C = "."c OrElse C = "("c OrElse C = ")"c OrElse C = "*"c OrElse C = "+"c OrElse C = "?"c OrElse C = "^"c OrElse C = "$"c Then
                Builder.Append(C)
            Else
                Builder.Append(Regex.Escape(C.ToString()))
            End If
            Position += 1
        Loop
        Return Builder.ToString()
    End Function

    Private Function TranslatePatternClass(Ch As Char, InClass As Boolean) As String
        Dim Lower As Char = Char.ToLowerInvariant(Ch)
        Dim IsUpper As Boolean = Char.IsUpper(Ch)
        If InClass AndAlso IsUpper Then IsUpper = False
        Select Case Lower
            Case "a"c
                Return If(IsUpper, "[^a-zA-Z]", If(InClass, "a-zA-Z", "[a-zA-Z]"))
            Case "d"c
                Return If(IsUpper, "\D", If(InClass, "0-9", "\d"))
            Case "l"c
                Return If(IsUpper, "[^a-z]", If(InClass, "a-z", "[a-z]"))
            Case "u"c
                Return If(IsUpper, "[^A-Z]", If(InClass, "A-Z", "[A-Z]"))
            Case "s"c
                Return If(IsUpper, "\S", If(InClass, "\s", "\s"))
            Case "w"c
                Return If(IsUpper, "[^a-zA-Z0-9]", If(InClass, "a-zA-Z0-9", "[a-zA-Z0-9]"))
            Case "x"c
                Return If(IsUpper, "[^0-9a-fA-F]", If(InClass, "0-9a-fA-F", "[0-9a-fA-F]"))
            Case "c"c
                Return If(IsUpper, "[^ -~]", If(InClass, "\u0000-\u001F\u007F", "[\u0000-\u001F\u007F]"))
            Case "p"c
                Return If(IsUpper, "\P{P}", If(InClass, "\p{P}", "\p{P}"))
            Case "g"c
                Return If(IsUpper, "[^!-~]", If(InClass, "!-~", "[!-~]"))
            Case Else
                Return Regex.Escape(Ch.ToString())
        End Select
    End Function

    Private Function StdStringByte(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Text As String = ArgText(Args, 0)
        If Text.Length = 0 Then Return Nothing
        Dim Index As Integer = If(Arg(Args, 1) Is Nothing, 1, CInt(ArgNumber(Args, 1)))
        If Index < 0 Then Index = Text.Length + Index + 1
        If Index < 1 OrElse Index > Text.Length Then Return Nothing
        Return CDbl(AscW(Text(Index - 1)))
    End Function

    Private Function StdStringChar(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Builder As New StringBuilder()
        For Each Item As Object In Args
            Builder.Append(ChrW(CInt(LuaUtils.ToNumber(Item))))
        Next
        Return Builder.ToString()
    End Function

    Private ReadOnly SharedRandom As New Random()

    Private Sub InstallMath(Interp As LuaInterpreter, Library As LuaTable)
        AddLibraryFunction(Library, "floor", AddressOf StdMathFloor)
        AddLibraryFunction(Library, "ceil", AddressOf StdMathCeil)
        AddLibraryFunction(Library, "abs", AddressOf StdMathAbs)
        AddLibraryFunction(Library, "sqrt", AddressOf StdMathSqrt)
        AddLibraryFunction(Library, "pow", AddressOf StdMathPow)
        AddLibraryFunction(Library, "fmod", AddressOf StdMathFmod)
        AddLibraryFunction(Library, "max", AddressOf StdMathMax)
        AddLibraryFunction(Library, "min", AddressOf StdMathMin)
        AddLibraryFunction(Library, "random", AddressOf StdMathRandom)
        AddLibraryFunction(Library, "randomseed", AddressOf StdMathRandomSeed)
        Library.SetValue("pi", Math.PI)
        Library.SetValue("huge", Double.MaxValue)
    End Sub

    Private Function StdMathFloor(Interp As LuaInterpreter, Args As Object()) As Object
        Return Math.Floor(ArgNumber(Args, 0))
    End Function

    Private Function StdMathCeil(Interp As LuaInterpreter, Args As Object()) As Object
        Return Math.Ceiling(ArgNumber(Args, 0))
    End Function

    Private Function StdMathAbs(Interp As LuaInterpreter, Args As Object()) As Object
        Return Math.Abs(ArgNumber(Args, 0))
    End Function

    Private Function StdMathSqrt(Interp As LuaInterpreter, Args As Object()) As Object
        Return Math.Sqrt(ArgNumber(Args, 0))
    End Function

    Private Function StdMathPow(Interp As LuaInterpreter, Args As Object()) As Object
        Return Math.Pow(ArgNumber(Args, 0), ArgNumber(Args, 1))
    End Function

    Private Function StdMathFmod(Interp As LuaInterpreter, Args As Object()) As Object
        Return CDbl(CLng(ArgNumber(Args, 0)) Mod CLng(ArgNumber(Args, 1)))
    End Function

    Private Function StdMathMax(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Result As Double = Double.MinValue
        For Each Item As Object In Args
            Result = Math.Max(Result, LuaUtils.ToNumber(Item))
        Next
        Return Result
    End Function

    Private Function StdMathMin(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Result As Double = Double.MaxValue
        For Each Item As Object In Args
            Result = Math.Min(Result, LuaUtils.ToNumber(Item))
        Next
        Return Result
    End Function

    Private Function StdMathRandom(Interp As LuaInterpreter, Args As Object()) As Object
        If Args.Length = 0 Then Return SharedRandom.NextDouble()
        If Args.Length = 1 Then Return CDbl(SharedRandom.Next(1, CInt(ArgNumber(Args, 0)) + 1))
        Dim Low As Integer = CInt(ArgNumber(Args, 0))
        Dim High As Integer = CInt(ArgNumber(Args, 1))
        If Low > High Then Return CDbl(Low)
        Return CDbl(SharedRandom.Next(Low, High + 1))
    End Function

    Private Function StdMathRandomSeed(Interp As LuaInterpreter, Args As Object()) As Object
        Return Nothing
    End Function

    Private Sub InstallOs(Interp As LuaInterpreter, Library As LuaTable)
        AddLibraryFunction(Library, "time", AddressOf StdOsTime)
        AddLibraryFunction(Library, "clock", AddressOf StdOsClock)
        AddLibraryFunction(Library, "date", AddressOf StdOsDate)
    End Sub

    Private Function StdOsTime(Interp As LuaInterpreter, Args As Object()) As Object
        Return CDbl(DateTimeOffset.Now.ToUnixTimeSeconds())
    End Function

    Private Function StdOsClock(Interp As LuaInterpreter, Args As Object()) As Object
        Return CDbl(Environment.TickCount)
    End Function

    Private Function StdOsDate(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Format As String = If(Arg(Args, 0) Is Nothing, "%Y-%m-%d %H:%M:%S", ArgText(Args, 0))
        Dim Now As DateTime = DateTime.Now
        Dim Result As String = Format
        Result = Result.Replace("%Y", Now.ToString("yyyy", CultureInfo.InvariantCulture))
        Result = Result.Replace("%m", Now.ToString("MM", CultureInfo.InvariantCulture))
        Result = Result.Replace("%d", Now.ToString("dd", CultureInfo.InvariantCulture))
        Result = Result.Replace("%H", Now.ToString("HH", CultureInfo.InvariantCulture))
        Result = Result.Replace("%M", Now.ToString("mm", CultureInfo.InvariantCulture))
        Result = Result.Replace("%S", Now.ToString("ss", CultureInfo.InvariantCulture))
        Return Result
    End Function

End Module

Public Class LuaScriptRuntime

    Public ReadOnly FilePath As String
    Public ReadOnly Interpreter As LuaInterpreter
    Public ReadOnly Scope As LuaScope
    Public ReadOnly Api As LuaTable
    Public ReadOnly Source As String
    Public ReadOnly LoadError As String

    Public Sub New(FilePath As String, Api As LuaTable, Optional PrintHandler As Action(Of String) = Nothing)
        Me.FilePath = FilePath
        Me.Api = If(Api, New LuaTable())
        Me.Source = IO.File.ReadAllText(FilePath, Encoding.UTF8)
        Me.Interpreter = New LuaInterpreter()
        Me.Scope = New LuaScope(Interpreter.Globals)
        Scope.Define("Plugin", Me.Api)
        Scope.Define("_G", Interpreter.Globals)
        Dim LogHandler As Action(Of String) = PrintHandler
        Dim PrintNative As Func(Of LuaInterpreter, Object(), Object) = Function(I As LuaInterpreter, A As Object()) As Object
                                                                        Dim Parts As New List(Of String)
                                                                        For Each Item As Object In A
                                                                            Parts.Add(LuaUtils.ToDisplayString(Item))
                                                                        Next
                                                                        Dim Text As String = String.Join(ChrW(9), Parts)
                                                                        If LogHandler IsNot Nothing Then LogHandler(Text)
                                                                        Return Nothing
                                                                    End Function
        Scope.Define("print", New LuaNativeFunction("print", PrintNative))
        Try
            Dim Chunk As List(Of LuaNode) = New LuaParser(New LuaLexer(Me.Source).Tokenize()).ParseChunk()
            Interpreter.Execute(Chunk, Scope)
        Catch Ex As Exception
            Me.LoadError = Ex.Message
        End Try
    End Sub

    Public ReadOnly Property IsLoaded As Boolean
        Get
            Return LoadError Is Nothing
        End Get
    End Property

    Public Function HasFunction(Name As String) As Boolean
        Return TypeOf Scope.GetValue(Name) Is LuaClosure
    End Function

    Public Function Invoke(Name As String, Args As Object()) As Object
        If Not HasFunction(Name) Then Return Nothing
        Dim Result As LuaTuple = Interpreter.Invoke(Scope.GetValue(Name), If(Args, New Object() {}), 0)
        If Result.Values.Length = 0 Then Return Nothing
        Return Result.Values(0)
    End Function

    Public Function InvokeAll(Name As String, Args As Object()) As Object()
        If Not HasFunction(Name) Then Return New Object() {}
        Dim Result As LuaTuple = Interpreter.Invoke(Scope.GetValue(Name), If(Args, New Object() {}), 0)
        Return Result.Values
    End Function

End Class