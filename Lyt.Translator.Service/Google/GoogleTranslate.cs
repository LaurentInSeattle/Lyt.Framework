namespace Lyt.Translator.Service.Google;

internal class GoogleTranslate
{
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:91.0) Gecko/20100101 Firefox/91.0";
    private const string GoogleTranslatorUrl = "https://translate.googleapis.com/translate_a/single?client=gtx&sl={0}&tl={1}&hl=en&dt=t&dt=bd&dj=1&source=icon&tk=467103.467103&q={2}";

    private readonly HttpClient client;

    private bool isBlocked;

    public GoogleTranslate()
    {
        this.client = new();
        this.client.DefaultRequestHeaders.Add("UserAgent", UserAgent);
        this.client.Timeout = TimeSpan.FromSeconds(10);
        this.isBlocked = false;
    }

    public async Task<Tuple<bool, string>> Translate(
        string sourceText, string sourceLanguageKey, string destinationLanguageKey)
    {
        if (this.isBlocked)
        {
            Debug.WriteLine(" Failed to translate: Blocked");
            return new Tuple<bool, string>(false, " Failed to translate: Blocked");
        }

        try
        {
            string encodedSourceText = HttpUtility.UrlEncode(sourceText);
            string url =
                string.Format(
                    GoogleTranslatorUrl, sourceLanguageKey, destinationLanguageKey, encodedSourceText);
            using var response = await this.client.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var stream = await response.Content.ReadAsStreamAsync();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string jsonText = reader.ReadToEnd();
                var responseObject = JsonSerializer.Deserialize(jsonText, AppJsonContext.Default.TranslationResponse);
                if (responseObject is TranslationResponse translationResponse)
                {
                    var sentences = translationResponse.Sentences;
                    if (sentences is not null && sentences.Count > 0)
                    {
                        string translation = string.Empty;
                        foreach (Sentence sentence in sentences)
                        {
                            string? maybeTranslation = sentence.Translation;
                            if (!string.IsNullOrWhiteSpace(maybeTranslation))
                            {
                                translation = string.Concat(translation, " ", maybeTranslation);
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(translation))
                        {
                            Debug.WriteLine(sourceText + " :  " + translation.Trim());
                            return new Tuple<bool, string>(true, translation.Trim());
                        }
                    }
                }

                throw new Exception("Deserialization Error");
            }
            else
            {
                // Assuming here this ia a block. 
                // If we are blocked do not submit additional requests
                this.isBlocked = true;
                Debug.WriteLine(" Failed to translate: " + response.ReasonPhrase);
                return new Tuple<bool, string>(false, response.ReasonPhrase ?? "No reason provided.");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return new Tuple<bool, string>(false, ex.Message);
        }
    }
}
