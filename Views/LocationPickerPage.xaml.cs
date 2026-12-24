using System.Collections.ObjectModel;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
using UltimateManager.Services;
using MauiMap = Microsoft.Maui.Controls.Maps.Map;

namespace UltimateManager.Views;

public partial class LocationPickerPage : ContentPage
{
    private readonly IPlaceSearchProvider _placeSearchProvider;
    private readonly TaskCompletionSource<LocationResult?> _result = new();
    private readonly CancellationTokenRegistration _cancellationRegistration;
    private readonly ObservableCollection<PlaceSuggestion> _suggestions = [];
    private readonly MauiMap _locationMap;
    private CancellationTokenSource? _searchCancellation;
    private CancellationTokenSource? _locationRequestCancellation;
    private bool _isApplyingSuggestion;
    private Pin? _selectedPin;
    private LocationResult? _selectedLocation;
    private bool _hasDisplayedInitialRegion;

    public LocationPickerPage(
        LocationResult? initialLocation,
        IPlaceSearchProvider placeSearchProvider,
        CancellationToken cancellationToken)
    {
        InitializeComponent();
        _placeSearchProvider = placeSearchProvider;
        _locationMap = new MauiMap
        {
            MapType = MapType.Street,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill
        };
        _locationMap.MapClicked += OnMapClicked;
        MapHost.Content = _locationMap;
        Suggestions.ItemsSource = _suggestions;

        if (initialLocation is not null)
        {
            SetSelectedLocation(initialLocation, moveMap: false);
        }

        MoveMapToInitialLocation(initialLocation);

        _cancellationRegistration = cancellationToken.Register(() => MainThread.BeginInvokeOnMainThread(Cancel));
    }

    public Task<LocationResult?> Result => _result.Task;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasDisplayedInitialRegion)
        {
            MoveMapToInitialLocation(_selectedLocation);
        }
    }

    private void MoveMapToInitialLocation(LocationResult? location)
    {
        var center = location is null
            ? new Location(48.8566, 2.3522)
            : new Location(location.Latitude, location.Longitude);
        _locationMap.MoveToRegion(MapSpan.FromCenterAndRadius(
            center,
            Distance.FromKilometers(location is null ? 5 : 1)));
        _hasDisplayedInitialRegion = true;
    }

    private async void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isApplyingSuggestion)
            return;

        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var cancellationToken = _searchCancellation.Token;

        SearchErrorLabel.IsVisible = false;

        try
        {
            if (string.IsNullOrWhiteSpace(e.NewTextValue) || e.NewTextValue.Trim().Length < 3)
            {
                _suggestions.Clear();
                Suggestions.IsVisible = false;
                return;
            }

            await Task.Delay(250, cancellationToken);
            var results = await _placeSearchProvider.SearchAsync(e.NewTextValue, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            _suggestions.Clear();
            foreach (var suggestion in results)
            {
                _suggestions.Add(suggestion);
            }

            Suggestions.IsVisible = _suggestions.Count > 0;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            _suggestions.Clear();
            Suggestions.IsVisible = false;
            ShowProviderError(exception,
                "La recherche d’adresse a échoué. Vous pouvez choisir un point directement sur la carte.");
        }
    }

    private void OnSearchButtonPressed(object? sender, EventArgs e)
    {
        Suggestions.IsVisible = _suggestions.Count > 0;
    }

    private async void OnSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not PlaceSuggestion suggestion)
        {
            return;
        }

        Suggestions.SelectedItem = null;
        Suggestions.IsVisible = false;
        _searchCancellation?.Cancel();
        _isApplyingSuggestion = true;
        SearchBar.Text = suggestion.Description;
        _isApplyingSuggestion = false;

        var request = BeginLocationRequest();
        try
        {
            var location = await _placeSearchProvider.GetLocationAsync(suggestion.PlaceId, request.Token);
            if (!IsCurrentLocationRequest(request))
                return;

            if (location is not null)
            {
                SetSelectedLocation(location, moveMap: true);
            }
            else
            {
                ShowProviderError(
                    new InvalidDataException("Google Places n’a renvoyé aucune coordonnée pour ce lieu."),
                    "Les coordonnées de cette adresse ne sont pas disponibles.");
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // A newer map tap or address selection superseded this request.
        }
        catch (Exception exception)
        {
            if (IsCurrentLocationRequest(request))
                ShowProviderError(exception,
                    "L’adresse détaillée n’a pas pu être récupérée. Vous pouvez tout de même choisir un point sur la carte.");
        }
        finally
        {
            EndLocationRequest(request);
        }
    }

    private async void OnMapClicked(object? sender, MapClickedEventArgs e)
    {
        var coordinates = new LocationResult(
            e.Location.Latitude,
            e.Location.Longitude,
            string.Empty);
        // Keep the map interaction immediate. Reverse geocoding enriches the
        // selected point asynchronously and must never replace a newer selection.
        SetSelectedLocation(coordinates, moveMap: false);

        var request = BeginLocationRequest();
        try
        {
            var address = await _placeSearchProvider.ResolveAddressAsync(
                coordinates.Latitude,
                coordinates.Longitude,
                request.Token);
            if (IsCurrentLocationRequest(request))
                SetSelectedLocation(coordinates with { Address = address ?? string.Empty }, moveMap: false);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // A newer map tap or address selection superseded this request.
        }
        catch (Exception exception)
        {
            if (IsCurrentLocationRequest(request))
                ShowProviderError(exception,
                    "Les coordonnées sont conservées, mais l’adresse correspondante n’a pas pu être déterminée.");
        }
        finally
        {
            EndLocationRequest(request);
        }
    }

    private CancellationTokenSource BeginLocationRequest()
    {
        _locationRequestCancellation?.Cancel();
        var request = new CancellationTokenSource();
        _locationRequestCancellation = request;
        return request;
    }

    private bool IsCurrentLocationRequest(CancellationTokenSource request) =>
        ReferenceEquals(_locationRequestCancellation, request) && !request.IsCancellationRequested;

    private void EndLocationRequest(CancellationTokenSource request)
    {
        if (ReferenceEquals(_locationRequestCancellation, request))
            _locationRequestCancellation = null;
        request.Dispose();
    }

    private void ShowProviderError(Exception exception, string fallbackMessage)
    {
        SearchErrorLabel.Text = GooglePlacesFailureClassifier.Classify(exception) switch
        {
            GooglePlacesFailureKind.Configuration =>
                "La recherche d’adresse n’est pas configurée. Vérifiez la configuration Google Maps de cette installation.",
            GooglePlacesFailureKind.AccessDenied =>
                "Google refuse la requête. Vérifiez les API activées et les restrictions de la clé Google Maps.",
            GooglePlacesFailureKind.QuotaExceeded =>
                "Le quota Google Maps est atteint. Réessayez plus tard.",
            GooglePlacesFailureKind.NetworkUnavailable =>
                "Connexion impossible au service d’adresses. Vérifiez votre connexion internet.",
            GooglePlacesFailureKind.ServiceUnavailable =>
                "Le service d’adresses est momentanément indisponible.",
            _ => fallbackMessage
        };
        SearchErrorLabel.IsVisible = true;
    }

    private void SetSelectedLocation(LocationResult location, bool moveMap)
    {
        _selectedLocation = location;
        CoordinatesLabel.Text = string.IsNullOrWhiteSpace(location.Address)
            ? $"Latitude : {location.Latitude:F6} · Longitude : {location.Longitude:F6}"
            : $"{location.Address}\nLatitude : {location.Latitude:F6} · Longitude : {location.Longitude:F6}";
        ConfirmButton.IsEnabled = true;

        var mapLocation = new Location(location.Latitude, location.Longitude);
        if (moveMap)
        {
            _locationMap.MoveToRegion(MapSpan.FromCenterAndRadius(mapLocation, Distance.FromKilometers(1)));
        }

        if (_selectedPin is not null)
        {
            _locationMap.Pins.Remove(_selectedPin);
        }

        _selectedPin = new Pin
        {
            Label = "Localisation sélectionnée",
            Address = location.Address,
            Location = mapLocation,
            Type = PinType.Place
        };
        _locationMap.Pins.Add(_selectedPin);
    }

    private async void OnConfirmClicked(object? sender, EventArgs e)
    {
        if (_selectedLocation is null)
        {
            return;
        }

        var address = string.IsNullOrWhiteSpace(_selectedLocation.Address)
            ? "Adresse non disponible"
            : _selectedLocation.Address;
        var message = $"Adresse : {address}\n" +
                      $"Latitude : {_selectedLocation.Latitude.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}\n" +
                      $"Longitude : {_selectedLocation.Longitude.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}\n\n" +
                      "Appliquer cette localisation au client ?";
        var confirmed = await DisplayAlertAsync("Confirmer la localisation", message, "Appliquer", "Annuler");
        if (!confirmed)
        {
            return;
        }

        _result.TrySetResult(_selectedLocation);
        _cancellationRegistration.Dispose();

        // Close the picker through its own navigation context. The caller only
        // consumes Result; it must not be responsible for dismissing this page.
        if (Navigation.ModalStack.Contains(this))
            await Navigation.PopModalAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (!_result.Task.IsCompleted)
        {
            _result.TrySetResult(null);
        }

        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = null;
        _locationRequestCancellation?.Cancel();
        _locationRequestCancellation = null;
        _cancellationRegistration.Dispose();
    }

    private async void Cancel()
    {
        _result.TrySetCanceled();
        if (Navigation.ModalStack.Contains(this))
            await Navigation.PopModalAsync();
    }
}
