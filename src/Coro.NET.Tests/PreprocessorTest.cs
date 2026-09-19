using Coroutines;
using System.Text;

namespace Coro.NET.Tests
{
    /// <summary>
    /// See https://www.chiark.greenend.org.uk/~sgtatham/coroutines.html.
    /// </summary>
    public class PreprocessorTest
    {
        const int Eof = -1;

        string value = string.Empty;
        readonly List<Token> tokens = [];

        static IEnumerable<int> Decompressor(TextReader input)
        {
            int c, len;

            while (true)
            {
                c = input.Read();
                if (c == Eof)
                {
                    break;
                }

                if (c == 0xFF)
                {
                    len = input.Read();
                    c = input.Read();
                    while (len-- > 0)
                    {
                        yield return c;
                    }
                }
                else
                {
                    yield return c;
                }
            }

            yield return c;
        }

        IEnumerable<object?> Parser()
        {
            var args = Coroutine.Args(new { c = Eof });
            int c = Eof;

            while (true)
            {
                // first char already in c
                if (Coroutine.Args(ref args)?.c == Eof)
                {
                    break;
                }

                if (Coroutine.Args(ref args)?.c is int i && char.IsAsciiLetter((char)(c = i)))
                {
                    do
                    {
                        AddToToken(c);
                        yield return null;
                    }
                    while (Coroutine.Args(ref args)?.c is int j && char.IsAsciiLetter((char)(c = j)));
                    GotToken(TokenType.Word);
                }

                AddToToken(c);
                GotToken(TokenType.Punct);
                yield return null;
            }
        }

        [Theory]
        [InlineData("", "")]
        [InlineData("text", "Word:text,Punct:\uffff")]
        [InlineData("text ", "Word:text,Punct: ")]
        [InlineData("b\u00ff\u0002ef ", "Word:beef,Punct: ")]
        [InlineData("b\u00ff\u0002ef f\u00ff\u0002od gud", "Word:beef,Punct: ,Word:food,Punct: ,Word:gud,Punct:\uffff")]
        public void CanConnectDecompressorToParser(
            string inputText, string expectedTokens)
        {
            var byteArray = Encoding.UTF8.GetBytes(inputText);
            var inputStream = new MemoryStream(byteArray);
            using var input = new StreamReader(inputStream);
            using var decompressor = Coroutine.Create(Decompressor(input));
            using var parser = Coroutine.Create(Parser());

            while (decompressor.Resume())
            {
                parser.Resume(new { c = decompressor.Result.ReturnValue });
            }

            var expected = expectedTokens
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(t =>
                {
                    var typeAndValue = t.Split(":");
                    return new Token(
                        Enum.Parse<TokenType>(typeAndValue[0]),
                        typeAndValue[1]);
                });
            Assert.Equal(expected, tokens);
        }

        private void AddToToken(int c)
        {
            value += (char)c;
        }

        private void GotToken(TokenType type)
        {
            tokens.Add(new(type, value));
            value = string.Empty;
        }

        record class Token(
            TokenType Type,
            string Value);

        enum TokenType
        {
            Word,
            Punct,
        }
    }
}