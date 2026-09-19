namespace Coro.NET.Tests
{
    /// <summary>
    /// See https://www.chiark.greenend.org.uk/~sgtatham/coroutines.html.
    /// </summary>
    public class PreprocessorTest
    {
        const int Eof = -1;

        string value = string.Empty;
        Token? token;

        IEnumerable<int> Decompressor(TextReader input)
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

        IEnumerable<object?> Parser(int c)
        {
            while (true)
            {
                // first char already in c
                if (c == Eof)
                {
                    break;
                }

                if (char.IsAsciiLetter((char)c))
                {
                    do
                    {
                        AddToToken(c);
                        yield return null;
                    }
                    while (char.IsAsciiLetter((char)c));
                    GotToken(TokenType.Word);
                }

                AddToToken(c);
                GotToken(TokenType.Punct);
                yield return null;
            }
        }

        [Fact]
        public void CanConnectDecompressorToParser()
        {

        }

        private void AddToToken(int c)
        {
            value = value + c;
        }

        private void GotToken(TokenType type)
        {
            token = new(type, value);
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