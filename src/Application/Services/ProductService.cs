using Application.Models;
using Domain.Entities;
using Domain.Interfaces;

namespace Application.Services;

public class ProductService
{
    private readonly IProductRepository _productRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly DolarService _dolarService;

    public ProductService(IProductRepository productRepository, ICategoryRepository categoryRepository, DolarService dolarService)
    {
        _productRepository = productRepository;
        _categoryRepository = categoryRepository;
        _dolarService = dolarService;
    }

    // Obtiene la cotizacion de la API externa una sola vez por operacion
    private async Task<double?> ObtenerCotizacion()
    {
        return await _dolarService.GetVentaOficial();
    }

    private static bool IsAdmin(string role) => role == "Admin" || role == "Superadmin";

    private HashSet<int> GetInactiveCategoryIds()
    {
        return _categoryRepository.List().Where(c => !c.Active).Select(c => c.Id).ToHashSet();
    }

    // Obtiene la lista completa de productos (filtrando si es cliente/anónimo)
    public async Task<List<ProductDto>> GetAll(string role)
    {
        var products = _productRepository.List();

        // Si NO es Admin ni Superadmin, mostramos únicamente los activos
        if (role != "Admin" && role != "Superadmin")
        {
            var inactiveCategoryIds = GetInactiveCategoryIds();
            products = products.Where(p => p.Active && !inactiveCategoryIds.Contains(p.CategoryId)).ToList();
        }

        var dolarVenta = await ObtenerCotizacion();
        return ProductDto.Create(products, dolarVenta);
    }

    // Busca un producto por ID
    public async Task<ProductDto> GetById(int id, string role)
    {
        var product = _productRepository.GetById(id);

        if (product == null)
        {
            throw new KeyNotFoundException($"No se encontró el producto con ID {id}.");
        }

        // Si el producto está inactivo y el usuario no es Admin ni Superadmin, simulamos que no existe (404)
        if (!IsAdmin(role) && (!product.Active || _categoryRepository.GetById(product.CategoryId)?.Active == false))
        {
            throw new KeyNotFoundException($"No se encontró el producto con ID {id}.");
        }

        var dolarVenta = await ObtenerCotizacion();
        return ProductDto.Create(product, dolarVenta);
    }

    // Busca productos por ID de categoría
    public async Task<List<ProductDto>> GetByCategoryId(int categoryId, string role)
    {
        var category = _categoryRepository.GetById(categoryId);
        if (category == null || (!category.Active && !IsAdmin(role)))
        {
            throw new KeyNotFoundException($"No se encontró la categoría con ID {categoryId}.");
        }

        var products = _productRepository.GetByCategoryId(categoryId);

        // Si no es Admin ni Superadmin, filtramos solo los activos de esa categoría
        if (role != "Admin" && role != "Superadmin")
        {
            products = products.Where(p => p.Active).ToList();
        }

        var dolarVenta = await ObtenerCotizacion();
        return ProductDto.Create(products, dolarVenta);
    }
    

    // Crea un producto utilizando el constructor de dominio
    public async Task<ProductDto> Create(PostProductRequest request)
    {
        var category = _categoryRepository.GetById(request.CategoryId);
        if (category == null)
        {
            throw new ArgumentException($"La categoria con ID {request.CategoryId} no existe.");
        }

        if (!category.Active)
        {
            throw new ArgumentException($"La categoría '{category.Name}' está inactiva. Activala para poder asignarle productos.");
        }

        var newProduct = new Product(
            request.Name,
            request.Description,
            (double)request.Price,
            request.Stock,
            request.Image,
            request.CategoryId
        );

        _productRepository.Add(newProduct);
        var dolarVenta = await ObtenerCotizacion();


        return ProductDto.Create(newProduct, dolarVenta);

    }

    // Realiza una eliminación lógica cambiando Active a false en lugar de borrar el registro físicamente
    public void Desactivate(int id)
    {
        var product = _productRepository.GetById(id);

        if (product == null)
        {
            throw new KeyNotFoundException($"No se encontró el producto con ID {id} para desactivarlo.");
        }

        // Validación: si ya estaba inactivo, avisamos
        if (!product.Active)
        {
            throw new ArgumentException("El producto ya se encuentra inactivo.");
        }

        // Ejecutamos el cambio de estado en el dominio
        product.Desactivate();

        // Actualizamos y guardamos los cambios en la base de datos
        _productRepository.Update(product);
        _productRepository.SaveChanges();
    }

    // Activa un producto que se encontraba inactivo
    public void Activate(int id)
    {
        var product = _productRepository.GetById(id);

        if (product == null)
        {
            throw new KeyNotFoundException($"No se encontró el producto con ID {id}.");
        }

        if (product.Active)
        {
            throw new ArgumentException("El producto ya se encuentra activo.");
        }

        // Ejecutamos el método de negocio de la entidad
        product.Activate();

        // Guardamos los cambios
        _productRepository.Update(product);
        _productRepository.SaveChanges();
    }

    // Modifica un producto utilizando el método de negocio de la entidad
     public async Task<ProductDto> Update(int id, PostProductRequest request)
    {
        var product = _productRepository.GetById(id);
        if (product == null)
        {
            throw new KeyNotFoundException("El producto no fue encontrado.");
        }

        var category = _categoryRepository.GetById(request.CategoryId);
        if (category == null)
        {
            throw new ArgumentException($"La categoria con ID {request.CategoryId} no existe.");
        }

        if (!category.Active && product.CategoryId != request.CategoryId)
        {
            throw new ArgumentException($"La categoría '{category.Name}' está inactiva. Activala para poder asignarle productos.");
        }

        product.Update(
            request.Name,
            request.Description,
            (double)request.Price,
            request.Stock,
            request.Image,
            request.CategoryId
        );

        _productRepository.Update(product);
        _productRepository.SaveChanges();

        var dolarVenta = await ObtenerCotizacion();

        return ProductDto.Create(product, dolarVenta);
    }
}