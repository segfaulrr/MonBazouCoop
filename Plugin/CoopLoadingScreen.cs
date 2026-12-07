using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace MonBazouCoop
{
    public class CoopLoadingScreen
    {
        private enum Stage
        {
            Inactive,
            FadeToLoading,
            ShowingLoading,
            FadeToGameBlack,
            FadeIntoGame
        }

        private Stage _stage = Stage.Inactive;
        private float _blackAlpha;
        private float _gameplayReadyTimer;
        private float _slideTimer;
        private string _statusText = "Подключение к миру и синхронизация...";

        private Texture2D _blackTex;
        private Texture2D _barBgTex;
        private Texture2D _barFillTex;
        private readonly List<Texture2D> _bgImages = new List<Texture2D>();
        private bool _bgTried;
        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;

        public bool IsActive => _stage != Stage.Inactive;

        public void BeginLoading(string status = "Загрузка мира и синхронизация кооператива...")
        {
            _statusText = status;
            _gameplayReadyTimer = 0f;
            if (_stage == Stage.Inactive || _stage == Stage.FadeIntoGame)
            {
                _stage = Stage.FadeToLoading;
            }
        }

        public void Update(bool inGameplay, float dt)
        {
            if (_stage == Stage.Inactive) return;

            _slideTimer += dt;

            switch (_stage)
            {
                case Stage.FadeToLoading:
                    _blackAlpha = Mathf.MoveTowards(_blackAlpha, 1f, dt * 2.4f);
                    if (_blackAlpha >= 0.999f)
                    {
                        _blackAlpha = 1f;
                        _stage = Stage.ShowingLoading;
                    }
                    break;

                case Stage.ShowingLoading:
                    _blackAlpha = Mathf.MoveTowards(_blackAlpha, 0f, dt * 2.0f);
                    if (inGameplay)
                    {
                        _gameplayReadyTimer += dt;
                        if (_gameplayReadyTimer >= 0.65f)
                            _stage = Stage.FadeToGameBlack;
                    }
                    else
                    {
                        _gameplayReadyTimer = 0f;
                    }
                    break;

                case Stage.FadeToGameBlack:
                    _blackAlpha = Mathf.MoveTowards(_blackAlpha, 1f, dt * 2.5f);
                    if (_blackAlpha >= 0.999f)
                    {
                        _blackAlpha = 1f;
                        _stage = Stage.FadeIntoGame;
                    }
                    break;

                case Stage.FadeIntoGame:
                    _blackAlpha = Mathf.MoveTowards(_blackAlpha, 0f, dt * 1.8f);
                    if (_blackAlpha <= 0.001f)
                    {
                        _blackAlpha = 0f;
                        _stage = Stage.Inactive;
                    }
                    break;
            }
        }

        private void EnsureAssets()
        {
            if (_blackTex == null)
            {
                _blackTex = new Texture2D(1, 1);
                _blackTex.SetPixel(0, 0, Color.black);
                _blackTex.Apply();
            }
            if (_barBgTex == null)
            {
                _barBgTex = new Texture2D(1, 1);
                _barBgTex.SetPixel(0, 0, new Color(1f, 1f, 1f, 0.16f));
                _barBgTex.Apply();
            }
            if (_barFillTex == null)
            {
                _barFillTex = new Texture2D(1, 1);
                _barFillTex.SetPixel(0, 0, new Color(0.96f, 0.62f, 0.04f, 1f));
                _barFillTex.Apply();
            }
            if (!_bgTried)
            {
                _bgTried = true;
                string assetsDir = Path.Combine(Paths.PluginPath, "MonBazouCoop_Assets");
                foreach (string fname in new[] { "loading_bg.jpg", "loading_bg_2.jpg", "loading_bg_3.jpg" })
                {
                    try
                    {
                        string p = Path.Combine(assetsDir, fname);
                        if (File.Exists(p))
                        {
                            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                            if (ImageConversion.LoadImage(tex, File.ReadAllBytes(p)))
                                _bgImages.Add(tex);
                        }
                    }
                    catch { }
                }
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 38,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _titleStyle.normal.textColor = Color.white;
            }
            if (_subStyle == null)
            {
                _subStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    alignment = TextAnchor.MiddleCenter
                };
                _subStyle.normal.textColor = new Color(0.82f, 0.86f, 0.92f, 1f);
            }
        }

        public void Draw()
        {
            if (_stage == Stage.Inactive) return;
            EnsureAssets();

            int prevDepth = GUI.depth;
            GUI.depth = -1000;
            Color prevColor = GUI.color;

            if (_stage == Stage.ShowingLoading || _stage == Stage.FadeToGameBlack)
            {
                GUI.color = new Color(0.06f, 0.08f, 0.11f, 1f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _blackTex);

                if (_bgImages.Count > 0)
                {
                    const float slideDuration = 3.5f;
                    const float fadeDuration = 0.8f;
                    float total = _slideTimer / slideDuration;
                    int idxA = ((int)Mathf.Floor(total)) % _bgImages.Count;
                    int idxB = (idxA + 1) % _bgImages.Count;
                    float localT = (_slideTimer % slideDuration);
                    float blend = _bgImages.Count > 1 && localT > (slideDuration - fadeDuration)
                        ? Mathf.Clamp01((localT - (slideDuration - fadeDuration)) / fadeDuration)
                        : 0f;

                    GUI.color = new Color(1f, 1f, 1f, 0.45f * (1f - blend));
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _bgImages[idxA], ScaleMode.ScaleAndCrop);
                    if (blend > 0.001f)
                    {
                        GUI.color = new Color(1f, 1f, 1f, 0.45f * blend);
                        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _bgImages[idxB], ScaleMode.ScaleAndCrop);
                    }
                }

                GUI.color = Color.white;
                float cy = Screen.height * 0.44f;
                GUI.Label(new Rect(0, cy - 40, Screen.width, 54), "MON BAZOU COOP", _titleStyle);

                int dots = ((int)(Time.unscaledTime * 2.5f) % 3) + 1;
                string animDots = new string('.', dots);
                GUI.Label(new Rect(0, cy + 20, Screen.width, 28), _statusText + animDots, _subStyle);

                float barW = Mathf.Min(420f, Screen.width * 0.6f);
                float barH = 6f;
                float bx = (Screen.width - barW) * 0.5f;
                float by = cy + 62f;

                GUI.DrawTexture(new Rect(bx, by, barW, barH), _barBgTex);
                float segW = barW * 0.32f;
                float t = Mathf.PingPong(Time.unscaledTime * 0.85f, 1f);
                float sx = bx + t * (barW - segW);
                GUI.DrawTexture(new Rect(sx, by, segW, barH), _barFillTex);
            }

            if (_blackAlpha > 0.001f)
            {
                GUI.color = new Color(0f, 0f, 0f, _blackAlpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _blackTex);
            }

            GUI.color = prevColor;
            GUI.depth = prevDepth;
        }
    }
}
