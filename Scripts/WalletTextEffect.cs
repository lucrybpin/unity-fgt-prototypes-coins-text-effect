using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace FGT.Prototypes.CoinsTextEffect
{
    public class WalletTextEffect : MonoBehaviour
    {
        const float AddCoinsTimeSmallAmount = 1f;
        const float AddCoinsTimeBigAmount = 2f;
        const int SingleSoundThreshold = 30;

        [SerializeField] TMP_Text _textCoins;
        [SerializeField] Color _inactiveTextColor;
        [SerializeField] Color _activeAddTextColor;
        [SerializeField] Color _activeRemoveTextColor;
        [SerializeField] AudioSource _audioSource;
        [SerializeField] AudioClip _standardSound;
        [SerializeField] AudioClip _singleSound;
        [SerializeField] bool _allowNegatives = false;

        int _current = 0;
        public int Current
        {
            get => _current;
            set
            {
                if (_current != value)
                    OnValueChanged?.Invoke();
                _current = value;
            }
        }

        int _target = 0;
        RectTransform _rectTransform;
        Queue<int> _coinsToAdd = new Queue<int>();
        bool _isAddingCoins = false;
        Sequence _sequence;
        Action OnValueChanged;

        WaitForSeconds[] _cachedWaitTimes;
        readonly WaitForSeconds _punchWait = new WaitForSeconds(0.3f);
        readonly WaitForSeconds _colorWait = new WaitForSeconds(0.25f);
        Coroutine _currentAudioCoroutine;

        void Awake()
        {
            _rectTransform = _textCoins.GetComponent<RectTransform>();
            InitializeCachedObjects();

        } // Awake

        void InitializeCachedObjects()
        {
            _cachedWaitTimes = new WaitForSeconds[100];
            for (int i = 0; i < _cachedWaitTimes.Length; i++)
            {
                _cachedWaitTimes[i] = new WaitForSeconds(i * 0.01f); // 0.00s to 0.99s
            }

        } // InitializeCachedObjects

        public void AddCoins(int coins)
        {
            if (coins <= 0) return;

            _coinsToAdd.Enqueue(coins);
            if (!_isAddingCoins)
            {
                SolveQueuedAnimation();
            }

        } // AddCoins

        public void RemoveCoins(int coins)
        {
            if (coins <= 0) return;

            _coinsToAdd.Enqueue(-coins);
            if (!_isAddingCoins)
            {
                SolveQueuedAnimation();
            }

        } // RemoveCoins

        void SolveQueuedAnimation()
        {
            if (_coinsToAdd.Count == 0)
            {
                _isAddingCoins = false;
                return;
            }

            _isAddingCoins = true;

            int coins = _coinsToAdd.Dequeue();
            _target = Current + coins;

            if (!_allowNegatives && _target < 0)
            {
                _target = 0;
            }

            int coinsDifference = Mathf.Abs(_target - Current);

            if (coinsDifference == 0)
            {
                SolveQueuedAnimation();
                return;
            }

            float time = (coins > 10000) ? AddCoinsTimeBigAmount : AddCoinsTimeSmallAmount;

            _audioSource.pitch = (_target > Current) ? 1.1f : 1.0f;

            switch (coinsDifference)
            {
                case <= 10:
                    HandleSmallDifference(time);
                    break;
                case <= 29:
                    StartCoroutine(AnimateWithMultipleSounds(coinsDifference, time));
                    break;
                default:
                    HandleLargeDifference(time);
                    break;
            }

        } // SolveQueuedAnimation

        void HandleSmallDifference(float time)
        {
            SetupTweenAndAnimation(time);
            ConfigureAudioSource(_singleSound, 1f, false);
            OnValueChanged += PlayTickSound;

        } // HandleSmallDifference

        void HandleLargeDifference(float time)
        {
            SetupTweenAndAnimation(time);

            if (Mathf.Approximately(time, AddCoinsTimeBigAmount))
            {
                ConfigureAudioSource(_standardSound, 0.5f, false);
                _currentAudioCoroutine = StartCoroutine(PlayLoopOnce());
            }
            else
            {
                ConfigureAudioSource(_standardSound, 0.5f, false);
                _audioSource.Play();
            }

        } // HandleLargeDifference

        void ConfigureAudioSource(AudioClip clip, float volume, bool loop)
        {
            _audioSource.clip = clip;
            _audioSource.volume = volume;
            _audioSource.loop = loop;

        } // ConfigureAudioSource

        IEnumerator AnimateWithMultipleSounds(int coinsDifference, float totalTime)
        {
            float timePerCoin = totalTime / coinsDifference;
            int direction = _target > Current ? 1 : -1;

            Color targetColor = _target > Current ? _activeAddTextColor : _activeRemoveTextColor;
            _textCoins.color = targetColor;

            WaitForSeconds waitTime = GetCachedWaitTime(timePerCoin);

            _audioSource.volume = 1;

            for (int i = 0; i < coinsDifference; i++)
            {
                Current += direction;
                _textCoins.text = GetCachedNumberString(Current);
                _audioSource.PlayOneShot(_singleSound, 1);

                yield return waitTime;
            }

            _rectTransform.DOPunchScale(new Vector3(0.05f, 0.25f, 0.25f), 0.3f, 10, 1);

            yield return _punchWait;
            _textCoins.color = _inactiveTextColor;
            yield return _colorWait;

            SolveQueuedAnimation();

        } // AnimateWithMultipleSounds

        void SetupTweenAndAnimation(float time)
        {
            _sequence?.Kill();

            Tweener addCoinsTween = DOVirtual.Int(Current, _target, time, UpdateCurrentValue)
                .OnComplete(() => OnValueChanged = null);

            Color activeColor = _target > Current ? _activeAddTextColor : _activeRemoveTextColor;
            Tweener colorActiveTween = _textCoins.DOColor(activeColor, 0.1f);
            Tweener punchTween = _rectTransform.DOPunchScale(new Vector3(0.05f, 0.25f, 0.25f), 0.3f, 10, 1);
            Tweener colorInactiveTween = _textCoins.DOColor(_inactiveTextColor, 0.2f);

            _sequence = DOTween.Sequence();
            _sequence.Append(addCoinsTween)
                     .Join(colorActiveTween)
                     .AppendInterval(0.25f)
                     .Append(punchTween)
                     .Append(colorInactiveTween)
                     .AppendCallback(SolveQueuedAnimation);

        } // SetupTweenAndAnimation

        void UpdateCurrentValue(int value)
        {
            Current = value;
            _textCoins.text = GetCachedNumberString(value);

        } // UpdateCurrentValue

        IEnumerator PlayLoopOnce()
        {
            _audioSource.loop = true;
            _audioSource.Play();
            _audioSource.volume = 1f;

            yield return new WaitForSeconds(_audioSource.clip.length);

            _audioSource.loop = false;
            yield return new WaitForSeconds(_audioSource.clip.length);

            _audioSource.Stop();
            _currentAudioCoroutine = null;

        } // PlayLoopOnce

        void PlayTickSound()
        {
            _audioSource.PlayOneShot(_singleSound);

        } // PlayTickSound

        string GetCachedNumberString(int number)
        {
            return number.ToString();

        } // GetCachedNumberString

        WaitForSeconds GetCachedWaitTime(float seconds)
        {
            int index = Mathf.FloorToInt(seconds * 100f);
            return (index >= 0 && index < _cachedWaitTimes.Length)
                ? _cachedWaitTimes[index]
                : new WaitForSeconds(seconds);

        } // GetCachedWaitTime

        void OnDisable()
        {
            // Clean up when disabled
            _sequence?.Kill();
            if (_currentAudioCoroutine != null)
            {
                StopCoroutine(_currentAudioCoroutine);
                _currentAudioCoroutine = null;
            }

        } // OnDisable

        public void Reset()
        {
            _sequence?.Kill();
            if (_currentAudioCoroutine != null)
            {
                StopCoroutine(_currentAudioCoroutine);
                _currentAudioCoroutine = null;
            }

            _coinsToAdd.Clear();
            _isAddingCoins = false;
            Current = 0;
            _target = 0;
            _textCoins.text = GetCachedNumberString(0);
            _textCoins.color = _inactiveTextColor;
            OnValueChanged = null;

        } // Reset

    } // End of class

} // End of namespace