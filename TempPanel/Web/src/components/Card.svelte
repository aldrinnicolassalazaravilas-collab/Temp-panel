<script>
  let { title = "", cls = "", children } = $props();
</script>

<div class="card {cls}">
  {#if title}<h3>{title}</h3>{/if}
  {#if children}{@render children()}{/if}
</div>
