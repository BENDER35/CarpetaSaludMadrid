package es.madrid.carpetasalud

import android.os.Bundle
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.CheckBox
import android.widget.EditText
import android.widget.Spinner
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity

class MainActivity : AppCompatActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)

        val spinner = findViewById<Spinner>(R.id.methodSpinner)
        val subjectInput = findViewById<EditText>(R.id.subjectInput)
        val dryRunCheck = findViewById<CheckBox>(R.id.dryRunCheck)
        val statusText = findViewById<TextView>(R.id.statusText)
        val accessButton = findViewById<Button>(R.id.accessButton)

        val methods = AuthMethod.entries.toList()
        spinner.adapter = ArrayAdapter(
            this,
            android.R.layout.simple_spinner_dropdown_item,
            methods.map { it.label }
        )

        accessButton.setOnClickListener {
            val method = methods[spinner.selectedItemPosition]
            val manager = CarpetaSaludManager(this, dryRun = dryRunCheck.isChecked)
            val result = manager.run(
                method = method,
                targetUrl = CarpetaSaludConfig.DEFAULT_TARGET,
                subjectHint = subjectInput.text?.toString()?.takeIf { it.isNotBlank() }
            )
            statusText.text = buildString {
                append(if (result.success) "OK: " else "ERROR: ")
                append(result.message)
                append("\n\n")
                append(result.details)
                result.openedUrl?.let {
                    append("\n\nURL: ")
                    append(it)
                }
            }
        }
    }
}
